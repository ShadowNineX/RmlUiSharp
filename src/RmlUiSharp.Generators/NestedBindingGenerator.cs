using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace RmlUiSharp.Generators;

public sealed partial class BindablePropertyGenerator
{
    private static readonly DiagnosticDescriptor InvalidGraph = new("RML005", "Unsupported nested binding graph",
        "'{0}' must reference an accessible, acyclic class with supported public [RmlBind] members. Use an explicit RmlStructure schema for other shapes.",
        "RmlUiSharp", DiagnosticSeverity.Error, true);

    private static void RegisterNestedBindings(IncrementalGeneratorInitializationContext context)
    {
        var candidates = context.SyntaxProvider.ForAttributeWithMetadataName("RmlUiSharp.RmlBindAttribute",
            static (node, _) => node is PropertyDeclarationSyntax,
            static (ctx, _) => ((IPropertySymbol)ctx.TargetSymbol, (PropertyDeclarationSyntax)ctx.TargetNode));
        context.RegisterSourceOutput(candidates, static (ctx, item) => GenerateNested(ctx, item.Item1, item.Item2));
    }

    private static bool IsReadable(IPropertySymbol property) => !property.IsStatic && !property.IsIndexer &&
        !property.ReturnsByRef && !property.ReturnsByRefReadonly && property.GetMethod?.DeclaredAccessibility == Accessibility.Public;

    private static bool HasRowMetadata(IPropertySymbol property) => property.GetAttributes().Any(a =>
        a.AttributeClass is { Name: "RmlRowTypeAttribute" } attribute && attribute.ContainingNamespace.ToDisplayString() == "RmlUiSharp");

    private static bool HasBind(IPropertySymbol property) => property.GetAttributes().Any(a =>
        a.AttributeClass?.ToDisplayString() == "RmlUiSharp.RmlBindAttribute");

    private static bool IsAccessible(INamedTypeSymbol type)
    {
        if (HasTypeParameter(type) || type.IsFileLocal) return false;
        for (var current = type; current is not null; current = current.ContainingType)
            if (current.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal)) return false;
        return true;
    }

    private static INamedTypeSymbol? GraphType(ITypeSymbol type) =>
        (ListElement(type) ?? type) is INamedTypeSymbol { TypeKind: TypeKind.Class } named && !IsScalar(named) ? named : null;

    private static IEnumerable<IPropertySymbol> BoundMembers(INamedTypeSymbol type)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var current = type; current is not null; current = current.BaseType)
            foreach (var member in current.GetMembers().OfType<IPropertySymbol>())
                if (names.Add(member.Name) && HasBind(member)) yield return member;
    }

    private static bool ValidSchema(INamedTypeSymbol type, HashSet<INamedTypeSymbol> active)
    {
        if (!IsAccessible(type) || active.Count >= 64 || !active.Add(type)) return false;
        var found = false;
        try
        {
            foreach (var member in BoundMembers(type))
            {
                if (!IsReadable(member)) return false;
                found = true;
                if (IsScalar(member.Type) || (ListElement(member.Type) is { } scalar && IsScalar(scalar))) continue;
                if (GraphType(member.Type) is not { } child || !ValidSchema(child, active)) return false;
                if ((ListElement(member.Type) ?? member.Type).NullableAnnotation == NullableAnnotation.Annotated) return false;
            }
            return found;
        }
        finally { active.Remove(type); }
    }

    private static bool CanGenerateNested(IPropertySymbol property)
    {
        if (!IsAccessible(property.ContainingType) || HasRowMetadata(property) || GraphType(property.Type) is not { } child)
            return false;
        if ((ListElement(property.Type) ?? property.Type).NullableAnnotation == NullableAnnotation.Annotated) return false;
        return ValidSchema(child, new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default));
    }

    private static bool CanImplementPartial(IPropertySymbol property, PropertyDeclarationSyntax syntax)
    {
        var owner = property.ContainingType;
        return owner.TypeKind == TypeKind.Class && !owner.IsRecord && !property.IsAbstract && property.SetMethod is not null &&
            syntax.Ancestors().OfType<TypeDeclarationSyntax>().All(t => t.Modifiers.Any(SyntaxKind.PartialKeyword) && !t.Modifiers.Any(SyntaxKind.FileKeyword)) &&
            (owner.BaseType?.SpecialType == SpecialType.System_Object || IsObservable(owner)) &&
            !owner.GetMembers().OfType<IEventSymbol>().Any(e => !e.IsStatic &&
                (e.Name == "PropertyChanged" || e.ExplicitInterfaceImplementations.Any(i => i.Name == "PropertyChanged")));
    }

    private static void GenerateNested(SourceProductionContext context, IPropertySymbol property, PropertyDeclarationSyntax syntax)
    {
        if (!IsReadable(property) || property.PartialDefinitionPart is not null || HasRowMetadata(property) || GraphType(property.Type) is not { } child)
            return;
        // The existing scalar-row attribute continues to serve generated flat list properties.
        if (property.IsPartialDefinition && property.PartialImplementationPart is null)
        {
            if (!CanImplementPartial(property, syntax) || (ListElement(property.Type) is not null && IsRow(child))) return;
            if (!CanGenerateNested(property)) return; // RML002 from the partial-property generator.
        }
        else if (!CanGenerateNested(property))
        {
            // Legacy handwritten unsupported types used to fail at runtime. Diagnose actual
            // accessible, attributed graphs now, without changing unrelated scalar/opaque types.
            if (IsAccessible(property.ContainingType) && BoundMembers(child).Any())
                context.ReportDiagnostic(Diagnostic.Create(InvalidGraph, syntax.Identifier.GetLocation(), property.Name));
            return;
        }
        var owner = TypeName(property.ContainingType);
        var id = StableId(owner + "." + property.Name);
        var source = new StringBuilder("// <auto-generated/>\n#nullable enable\n#pragma warning disable CA2255 // Static schema registration.\nnamespace RmlUiSharp.Generated;\ninternal static class NestedBinding_");
        source.Append(id).AppendLine("\n{").AppendLine("    [global::System.Runtime.CompilerServices.ModuleInitializer]")
            .AppendLine("    internal static void Register()").AppendLine("    {")
            .Append("        global::RmlUiSharp.RmlGeneratedBindings.Register").Append(ListElement(property.Type) is null ? "Structure" : "Collection")
            .Append('<').Append(owner).Append(", ").Append(TypeName(child)).Append(">(")
            .Append(Literal(property.Name)).Append(", static owner => owner.@").Append(property.Name).AppendLine(",");
        AppendSchema(source, child, 0, 3);
        source.AppendLine(");").AppendLine("    }").AppendLine("}");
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
                if (member.SetMethod is { DeclaredAccessibility: Accessibility.Public, IsInitOnly: false })
                    code.Append(", static (item, value) => item.@").Append(member.Name).Append(" = value");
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
