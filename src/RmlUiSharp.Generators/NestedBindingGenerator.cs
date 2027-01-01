using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace RmlUiSharp.Generators;

public sealed partial class BindablePropertyGenerator
{
    private static readonly DiagnosticDescriptor InvalidGraph = new("RML005", "Unsupported nested binding graph",
        "'{0}' must reference an accessible, acyclic class or a list of structs with supported public [RmlBind] members. Use an explicit binding schema for other shapes.",
        "RmlUiSharp", DiagnosticSeverity.Error, true);

    private static void RegisterNestedBindings(IncrementalGeneratorInitializationContext context)
    {
        var candidates = context.SyntaxProvider.ForAttributeWithMetadataName("RmlUiSharp.RmlBindAttribute",
            static (node, _) => node is PropertyDeclarationSyntax,
            static (ctx, _) => (Property: (IPropertySymbol)ctx.TargetSymbol, Syntax: (PropertyDeclarationSyntax)ctx.TargetNode, ctx.SemanticModel.Compilation));
        context.RegisterSourceOutput(candidates, static (ctx, item) => GenerateNested(ctx, item.Property, item.Syntax, item.Compilation));
    }

    private static bool IsReadable(IPropertySymbol property) => !property.IsStatic && !property.IsIndexer &&
        !property.ReturnsByRef && !property.ReturnsByRefReadonly && property.GetMethod?.DeclaredAccessibility == Accessibility.Public;

    private static bool HasRowMetadata(IPropertySymbol property) => property.GetAttributes().Any(a =>
        a.AttributeClass is { Name: "RmlRowTypeAttribute" } attribute && attribute.ContainingNamespace.ToDisplayString() == "RmlUiSharp");

    private static bool HasBind(IPropertySymbol property) => property.GetAttributes().Any(a =>
        a.AttributeClass?.ToDisplayString() == "RmlUiSharp.RmlBindAttribute");

    private static bool IsAccessible(ITypeSymbol type, Compilation compilation, ISymbol scope) => type switch
    {
        IArrayTypeSymbol array => IsAccessible(array.ElementType, compilation, scope),
        INamedTypeSymbol named => !named.IsFileLocal && !named.IsUnboundGenericType &&
            compilation.IsSymbolAccessibleWithin(named, scope) &&
            (named.ContainingType is null || IsAccessible(named.ContainingType, compilation, scope)) &&
            named.TypeArguments.All(argument => IsAccessible(argument, compilation, scope)),
        _ => type.TypeKind == TypeKind.Dynamic
    };

    private static (ISymbol Scope, TypeDeclarationSyntax? Anchor)? RegistrationPlacement(
        INamedTypeSymbol owner, PropertyDeclarationSyntax syntax, Compilation compilation)
    {
        // Generated registrations use the class-constrained TOwner parameter, including interfaces.
        if (!owner.IsReferenceType) return null;
        if (IsAccessible(owner, compilation, compilation.Assembly)) return (compilation.Assembly, null);
        var anchor = syntax.Ancestors().OfType<TypeDeclarationSyntax>().LastOrDefault();
        if (anchor is not (ClassDeclarationSyntax or StructDeclarationSyntax or RecordDeclarationSyntax) ||
            anchor.TypeParameterList is not null || !anchor.Modifiers.Any(SyntaxKind.PartialKeyword) ||
            anchor.Modifiers.Any(SyntaxKind.FileKeyword)) return null;

        // An internal module initializer in an accessible top-level partial type can refer to its private model types.
        var scope = owner;
        while (scope.ContainingType is { } parent) scope = parent;
        return IsAccessible(owner, compilation, scope) ? (scope, anchor) : null;
    }

    private static INamedTypeSymbol? GraphType(ITypeSymbol type) =>
        (ListElement(type) ?? type) is INamedTypeSymbol { TypeKind: TypeKind.Class } named && !IsScalar(named) ? named : null;

    private static INamedTypeSymbol? RootGraphType(ITypeSymbol type) =>
        ListElement(type) is INamedTypeSymbol { TypeKind: TypeKind.Struct, IsRefLikeType: false } value && !IsScalar(value)
            ? value
            : GraphType(type);

    private static IEnumerable<IPropertySymbol> BoundMembers(INamedTypeSymbol type)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var current = type; current is not null; current = current.BaseType)
            foreach (var member in current.GetMembers().OfType<IPropertySymbol>())
                if (names.Add(member.Name) && HasBind(member)) yield return member;
    }

    private static bool ValidSchema(INamedTypeSymbol type, HashSet<INamedTypeSymbol> active, Compilation compilation, ISymbol scope)
    {
        if (!IsAccessible(type, compilation, scope) || active.Count >= 64 || !active.Add(type)) return false;
        var found = false;
        try
        {
            foreach (var member in BoundMembers(type))
            {
                if (!IsReadable(member)) return false;
                found = true;
                if (IsScalar(member.Type)) continue;
                if (type.IsValueType) return false;
                if (ListElement(member.Type) is { } scalar && IsScalar(scalar)) continue;
                if (GraphType(member.Type) is not { } child || !ValidSchema(child, active, compilation, scope)) return false;
                if ((ListElement(member.Type) ?? member.Type).NullableAnnotation == NullableAnnotation.Annotated) return false;
            }
            return found;
        }
        finally { active.Remove(type); }
    }

    private static bool CanGenerateNested(IPropertySymbol property, PropertyDeclarationSyntax syntax, Compilation compilation)
    {
        if (HasTypeParameter(property.ContainingType)) return CanGenerateClosedNested(property, compilation);
        if (HasRowMetadata(property) || RootGraphType(property.Type) is not { } child ||
            RegistrationPlacement(property.ContainingType, syntax, compilation) is not { } placement)
            return false;
        return CanGenerateNested(property, child, compilation, placement.Scope);
    }

    private static bool CanGenerateNested(IPropertySymbol property, INamedTypeSymbol child, Compilation compilation, ISymbol scope) =>
        (ListElement(property.Type) ?? property.Type).NullableAnnotation != NullableAnnotation.Annotated &&
        ValidSchema(child, new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default), compilation, scope);

    private static bool CanImplementPartial(IPropertySymbol property, PropertyDeclarationSyntax syntax)
    {
        var owner = property.ContainingType;
        return owner.TypeKind == TypeKind.Class && !owner.IsRecord && !property.IsAbstract && property.SetMethod is not null &&
            syntax.Ancestors().OfType<TypeDeclarationSyntax>().All(t => t.Modifiers.Any(SyntaxKind.PartialKeyword) && !t.Modifiers.Any(SyntaxKind.FileKeyword)) &&
            (owner.BaseType?.SpecialType == SpecialType.System_Object || IsObservable(owner)) &&
            !owner.GetMembers().OfType<IEventSymbol>().Any(e => !e.IsStatic &&
                (e.Name == "PropertyChanged" || e.ExplicitInterfaceImplementations.Any(i => i.Name == "PropertyChanged")));
    }

    private static void GenerateNested(SourceProductionContext context, IPropertySymbol property, PropertyDeclarationSyntax syntax,
        Compilation compilation)
    {
        if (!IsReadable(property) || property.PartialDefinitionPart is not null || HasRowMetadata(property) || RootGraphType(property.Type) is not { } child)
            return;
        // The existing scalar-row attribute continues to serve generated flat list properties.
        bool needsImplementation = property.IsPartialDefinition && property.PartialImplementationPart is null;
        if (needsImplementation && (!CanImplementPartial(property, syntax) ||
            (child.IsReferenceType && ListElement(property.Type) is not null && IsRow(child)))) return;
        if (RegistrationPlacement(property.ContainingType, syntax, compilation) is not { } placement) return;
        if (!CanGenerateNested(property, child, compilation, placement.Scope))
        {
            // The partial-property generator reports RML002 for this case. Report handwritten attributed graphs here.
            if (!needsImplementation && BoundMembers(child).Any())
                context.ReportDiagnostic(Diagnostic.Create(InvalidGraph, syntax.Identifier.GetLocation(), property.Name));
            return;
        }
        EmitNestedRegistration(context, property, child, placement.Anchor);
    }

    private static void EmitNestedRegistration(SourceProductionContext context, IPropertySymbol property, INamedTypeSymbol child,
        TypeDeclarationSyntax? anchor)
    {
        var owner = TypeName(property.ContainingType);
        var id = StableId(owner + "." + property.Name);
        var source = new StringBuilder("// <auto-generated/>\n#nullable enable\n#pragma warning disable CA2255 // Static schema registration.\n");
        int indent = 0;
        if (anchor is not null)
        {
            var ns = property.ContainingType.ContainingNamespace;
            if (!ns.IsGlobalNamespace) source.Append("namespace ").Append(ns.ToDisplayString()).AppendLine(";");
            source.Append("partial ").Append(anchor.Keyword.Text).Append(' ');
            if (anchor is RecordDeclarationSyntax record && !record.ClassOrStructKeyword.IsKind(SyntaxKind.None))
                source.Append(record.ClassOrStructKeyword.Text).Append(' ');
            source.AppendLine(anchor.Identifier.Text).AppendLine("{");
            indent = 1;
        }
        else source.AppendLine("namespace RmlUiSharp.Generated;");

        StringBuilder Line(int offset) => source.Append(' ', (indent + offset) * 4);
        Line(0).Append("internal static class NestedBinding_").AppendLine(id);
        Line(0).AppendLine("{");
        Line(1).AppendLine("[global::System.Runtime.CompilerServices.ModuleInitializer]");
        Line(1).AppendLine("internal static void Register()");
        Line(1).AppendLine("{");
        var binding = child.IsValueType ? "ValueCollection" : ListElement(property.Type) is null ? "Structure" : "Collection";
        Line(2).Append("global::RmlUiSharp.RmlGeneratedBindings.Register").Append(binding)
            .Append('<').Append(owner).Append(", ").Append(TypeName(child)).Append(">(")
            .Append(Literal(property.Name)).Append(", static owner => owner.@").Append(property.Name).AppendLine(",");
        AppendSchema(source, child, 0, indent + 3);
        source.AppendLine(");");
        Line(1).AppendLine("}");
        Line(0).AppendLine("}");
        if (anchor is not null) source.AppendLine("}");
        context.AddSource("NestedBinding_" + id + ".g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static string TypeName(ITypeSymbol type) => type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)
        .ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
    private static string ScalarTypeName(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier |
            SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers | SymbolDisplayMiscellaneousOptions.UseSpecialTypes));
    private static string Literal(string value) => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(value, true);

    private static string BindingName(IPropertySymbol property)
    {
        var attribute = property.GetAttributes().First(a => a.AttributeClass?.ToDisplayString() == "RmlUiSharp.RmlBindAttribute");
        return attribute.ConstructorArguments.Length > 0 && attribute.ConstructorArguments[0].Value is string alias
            ? Literal(alias) : "global::System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(" + Literal(property.Name) + ")";
    }

    private static void AppendSchema(StringBuilder code, INamedTypeSymbol type, int depth, int indent)
    {
        code.Append(' ', indent * 4).Append("static schema").Append(depth).AppendLine(" =>")
            .Append(' ', indent * 4).AppendLine("{");
        foreach (var member in BoundMembers(type))
        {
            code.Append(' ', (indent + 1) * 4).Append("schema").Append(depth).Append('.');
            var element = ListElement(member.Type);
            if (IsScalar(member.Type))
            {
                code.Append("Member<").Append(ScalarTypeName(member.Type)).Append(">(").Append(BindingName(member)).Append(", static item => item.@").Append(member.Name);
                if (member.SetMethod is { DeclaredAccessibility: Accessibility.Public } setter)
                {
                    if (type.IsValueType)
                        code.Append(", static (item, value) => item with { @").Append(member.Name).Append(" = value }");
                    else if (!setter.IsInitOnly)
                        code.Append(", static (item, value) => item.@").Append(member.Name).Append(" = value");
                }
            }
            else if (element is not null && IsScalar(element))
                code.Append("Collection<").Append(ScalarTypeName(element)).Append(">(").Append(BindingName(member)).Append(", static item => item.@").Append(member.Name);
            else
            {
                var child = GraphType(member.Type)!;
                code.Append(element is null ? "Structure<" : "Collection<").Append(TypeName(child)).Append(">(")
                    .Append(BindingName(member)).Append(", static item => item.@").Append(member.Name).AppendLine(",");
                AppendSchema(code, child, depth + 1, indent + 2);
            }
            code.AppendLine(");");
        }
        code.Append(' ', indent * 4).Append('}');
    }

    private static string StableId(string text)
    {
        // FNV-1a is deterministic across compiler processes; use a 64-bit identifier for hint names.
        ulong hash = 14695981039346656037UL;
        foreach (char character in text) hash = unchecked((hash ^ character) * 1099511628211UL);
        return hash.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
    }
}
