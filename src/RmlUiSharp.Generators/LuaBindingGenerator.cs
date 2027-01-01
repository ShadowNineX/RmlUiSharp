using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace RmlUiSharp.Generators;

/// <summary>Generates typed RmlUi Lua bindings without runtime member discovery.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class LuaBindingGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor InvalidObject = new("RML007", "Invalid Lua object declaration",
        "'{0}' must be a non-static partial class with annotated Lua members, nested only in non-file-local partial types",
        "RmlUiSharp", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor InvalidMember = new("RML008", "Unsupported Lua member",
        "Cannot expose '{0}' to Lua: {1}", "RmlUiSharp", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor DuplicateName = new("RML009", "Duplicate Lua member name",
        "Lua member name '{0}' is already in use on '{1}'", "RmlUiSharp", DiagnosticSeverity.Error, true);

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var objects = context.SyntaxProvider.ForAttributeWithMetadataName("RmlUiSharp.RmlLuaObjectAttribute",
            static (node, _) => node is TypeDeclarationSyntax,
            static (ctx, _) => (Owner: (INamedTypeSymbol)ctx.TargetSymbol, Syntax: (TypeDeclarationSyntax)ctx.TargetNode,
                IncludeInheritedMembers: ctx.Attributes[0].NamedArguments.Any(pair =>
                    pair.Key == "IncludeInheritedMembers" && pair.Value.Value is true)));
        context.RegisterSourceOutput(objects, static (ctx, item) => Generate(ctx, item.Owner, item.Syntax, item.IncludeInheritedMembers));
    }

    private static void Generate(SourceProductionContext context, INamedTypeSymbol owner, TypeDeclarationSyntax syntax,
        bool includeInheritedMembers)
    {
        var declarations = syntax.AncestorsAndSelf().OfType<TypeDeclarationSyntax>().Reverse().ToArray();
        if (owner.IsStatic || owner.TypeKind != TypeKind.Class ||
            declarations.Any(t => !t.Modifiers.Any(SyntaxKind.PartialKeyword) || t.Modifiers.Any(SyntaxKind.FileKeyword)))
        {
            context.ReportDiagnostic(Diagnostic.Create(InvalidObject, syntax.Identifier.GetLocation(), owner.Name));
            return;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        var overriddenMembers = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var bindings = new StringBuilder();
        bool failed = false, copies = false;
        foreach (var member in GetCandidates(owner, includeInheritedMembers))
        {
            var attribute = member.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() is
                "RmlUiSharp.RmlLuaPropertyAttribute" or "RmlUiSharp.RmlLuaMethodAttribute");
            if (attribute is null || overriddenMembers.Contains(member)) continue;
            for (var overridden = GetOverriddenMember(member); overridden is not null; overridden = GetOverriddenMember(overridden))
                overriddenMembers.Add(overridden);

            var name = attribute.ConstructorArguments.FirstOrDefault().Value as string ?? SnakeCase(member.Name);
            var location = member.Locations.FirstOrDefault(static location => location.IsInSource) ?? syntax.Identifier.GetLocation();
            if (!names.Add(name))
            {
                context.ReportDiagnostic(Diagnostic.Create(DuplicateName, location, name, owner.Name));
                failed = true;
                continue;
            }

            var writable = attribute.NamedArguments.Any(pair => pair.Key == "Writable" && pair.Value.Value is true);
            if (Validate(member, name, writable) is { } problem)
            {
                context.ReportDiagnostic(Diagnostic.Create(InvalidMember, location, member.Name, problem));
                failed = true;
                continue;
            }

            var receiver = SymbolEqualityComparer.Default.Equals(member.ContainingType, owner) ? "target" :
                $"(({member.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})target)";
            var access = receiver + ".@" + member.Name;
            if (member is IPropertySymbol property)
            {
                bindings.Append("        schema.Property(").Append(Literal(name)).Append(", static target => ").Append(access);
                if (writable)
                    bindings.Append(", static (target, value) => ").Append(access).Append(" = ").Append(Read(property.Type, "value", name));
                bindings.AppendLine(");");
            }
            else if (member is IMethodSymbol method)
            {
                int count = method.Parameters.Length;
                bindings.Append(ReturnsLuaResults(method) ? "        schema.MethodWithResults(" : "        schema.Method(")
                    .Append(Literal(name)).AppendLine(", static (target, args) =>")
                    .AppendLine("        {")
                    .Append("            if (args.Length != ").Append(count).Append(") throw new global::System.ArgumentException(")
                    .Append(Literal($"Lua method '{name}' expects {count} arguments.")).AppendLine(");")
                    .Append("            ").Append(method.ReturnsVoid ? "" : "return ").Append(access).Append('(')
                    .Append(string.Join(", ", method.Parameters.Select(p => Read(p.Type, $"args[{p.Ordinal}]", name))))
                    .AppendLine(");");
                if (method.ReturnsVoid) bindings.AppendLine("            return null;");
                bindings.AppendLine("        });");
            }
        }

        if (failed) return;
        if (names.Count == 0)
        {
            context.ReportDiagnostic(Diagnostic.Create(InvalidObject, syntax.Identifier.GetLocation(), owner.Name));
            return;
        }

        var type = owner.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var contract = $"global::RmlUiSharp.IRmlLuaObject<{type}>";
        var schema = $"global::RmlUiSharp.RmlLuaObject<{type}>";
        var code = new StringBuilder("// <auto-generated/>\n#nullable enable\n");
        var hint = new StringBuilder();
        if (!owner.ContainingNamespace.IsGlobalNamespace)
        {
            code.Append("namespace ").Append(owner.ContainingNamespace.ToDisplayString()).AppendLine(";");
            hint.Append(owner.ContainingNamespace.ToDisplayString()).Append('.');
        }
        foreach (var declaration in declarations)
        {
            code.Append("partial ").Append(declaration.Keyword.Text).Append(' ');
            if (declaration is RecordDeclarationSyntax record && !record.ClassOrStructKeyword.IsKind(SyntaxKind.None))
                code.Append(record.ClassOrStructKeyword.Text).Append(' ');
            code.Append(declaration.Identifier.Text);
            if (declaration.TypeParameterList is { } parameters)
                code.Append('<').Append(string.Join(", ", parameters.Parameters.Select(p => p.Identifier.Text))).Append('>');
            if (declaration == syntax) code.Append(" : ").Append(contract);
            code.AppendLine().AppendLine("{");
            hint.Append(declaration.Identifier.ValueText).Append('-').Append(declaration.Arity).Append('.');
        }
        code.Append("    static ").Append(schema).Append(' ').Append(contract).AppendLine(".CreateLuaSchema()")
            .AppendLine("    {")
            .Append("        var schema = new ").Append(schema).Append("()")
            .AppendLine(copies ? ".AllowVectorAndColorArguments();" : ";")
            .Append(bindings)
            .AppendLine("        return schema;")
            .AppendLine("    }");
        foreach (var _ in declarations) code.AppendLine("}");
        context.AddSource(hint + "RmlLua.g.cs", SourceText.From(code.ToString(), Encoding.UTF8));

        // Cast the complete argument to its declared type so overload resolution cannot select a different method.
        string Read(ITypeSymbol symbol, string value, string name)
        {
            var kind = Kind(symbol)!;
            bool nullable = symbol.NullableAnnotation == NullableAnnotation.Annotated ||
                            symbol.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
            var target = kind + (nullable ? "?" : "");
            copies |= kind.StartsWith("global::", StringComparison.Ordinal);
            var cases = kind switch
            {
                "int" => "long n when n >= int.MinValue && n <= int.MaxValue => (int)n, " +
                         "double n when n >= int.MinValue && n <= int.MaxValue && global::System.Math.Truncate(n) == n => (int)n, ",
                "long" => "long n => n, double n when n >= -9007199254740992d && n <= 9007199254740992d && global::System.Math.Truncate(n) == n => (long)n, ",
                "double" => "double n => n, long n when (double)n < 9223372036854775808d && (long)(double)n == n => (double)n, ",
                _ => $"{kind} item => item, "
            };
            if (nullable) cases += $"null => ({target})null, ";
            var error = Literal($"Lua member '{name}' expected {target}.");
            return $"({target})({value} switch {{ {cases}_ => throw new global::System.ArgumentException({error}) }})";
        }
    }

    private static IEnumerable<ISymbol> GetCandidates(INamedTypeSymbol owner, bool includeInheritedMembers)
    {
        foreach (var member in owner.GetMembers())
            yield return member;
        if (!includeInheritedMembers)
            yield break;

        for (var type = owner.BaseType; type is not null; type = type.BaseType)
            foreach (var member in type.GetMembers())
                if (!member.IsStatic && member.DeclaredAccessibility == Accessibility.Public)
                    yield return member;
    }

    private static ISymbol? GetOverriddenMember(ISymbol member) => member switch
    {
        IPropertySymbol property => property.OverriddenProperty,
        IMethodSymbol method => method.OverriddenMethod,
        _ => null
    };

    private static string? Validate(ISymbol member, string name, bool writable)
    {
        if (string.IsNullOrWhiteSpace(name) || name.IndexOf('\0') >= 0)
            return "supply a nonempty member name without null characters";
        if (member.IsStatic || member.DeclaredAccessibility != Accessibility.Public)
            return "only public instance members are supported";
        if (member is IPropertySymbol property)
        {
            if (property.IsIndexer || property.RefKind != RefKind.None || property.GetMethod?.DeclaredAccessibility != Accessibility.Public)
                return "a non-indexed property with a public getter is required";
            if (writable && property.SetMethod is not { DeclaredAccessibility: Accessibility.Public, IsInitOnly: false })
                return "Writable requires a public setter with no init restriction";
            if (Kind(property.Type) is null) return "unsupported Lua property type";
        }
        else if (member is IMethodSymbol method)
        {
            if (method.MethodKind != MethodKind.Ordinary || method.IsGenericMethod || method.IsAsync || method.IsVararg ||
                method.RefKind != RefKind.None || method.Parameters.Length > 32 ||
                method.Parameters.Any(p => p.RefKind != RefKind.None || p.IsParams || p.IsOptional))
                return "use a synchronous non-generic method with up to 32 required by-value parameters";
            if ((!method.ReturnsVoid && !ReturnsLuaResults(method) && Kind(method.ReturnType) is null) ||
                method.Parameters.Any(p => Kind(p.Type) is null))
                return "unsupported Lua parameter or return type";
        }
        return null;
    }

    private static bool ReturnsLuaResults(IMethodSymbol method) =>
        method.ReturnType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == "global::RmlUiSharp.RmlLuaResults";

    private static string? Kind(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
            type = nullable.TypeArguments[0];
        if (type is INamedTypeSymbol { IsTupleType: true, TupleElements.Length: 2 } tuple &&
            tuple.TupleElements.All(t => t.Type.SpecialType == SpecialType.System_Int32))
            return "global::System.ValueTuple<int, int>";
        return type.SpecialType switch
        {
            SpecialType.System_Boolean => "bool",
            SpecialType.System_Int32 => "int",
            SpecialType.System_Int64 => "long",
            SpecialType.System_Double => "double",
            SpecialType.System_String => "string",
            _ => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) switch
            {
                "global::System.Numerics.Vector2" or "global::RmlUiSharp.RmlColor" or "global::RmlUiSharp.RmlColorF" => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                _ => null
            }
        };
    }

    private static string Literal(string value) => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(value, true);

    private static string SnakeCase(string name)
    {
        var result = new StringBuilder();
        for (int i = 0; i < name.Length; ++i)
        {
            if (char.IsUpper(name[i]) && i > 0 && (char.IsLower(name[i - 1]) || char.IsDigit(name[i - 1]) ||
                (char.IsUpper(name[i - 1]) && i + 1 < name.Length && char.IsLower(name[i + 1]))))
                result.Append('_');
            result.Append(char.ToLowerInvariant(name[i]));
        }
        return result.ToString();
    }
}
