using Microsoft.CodeAnalysis;

namespace RmlUiSharp.Generators;

public sealed partial class BindablePropertyGenerator
{
    private static readonly DiagnosticDescriptor InvalidClosedSchema = new("RML006", "Unsupported closed binding schema",
        "Cannot generate the schema for '{0}': {1}", "RmlUiSharp", DiagnosticSeverity.Error, true);

    private static IEnumerable<(ITypeSymbol Model, AttributeData Attribute)> ClosedSchemaRequests(Compilation compilation)
    {
        var marker = compilation.GetTypeByMetadataName("RmlUiSharp.RmlGenerateSchemaAttribute`1");
        if (marker is null) yield break;
        foreach (var attribute in compilation.Assembly.GetAttributes())
            if (attribute.AttributeClass is { } type && SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, marker))
                yield return (type.TypeArguments[0], attribute);
    }

    private static bool IsClosedModel(INamedTypeSymbol model, Compilation compilation) =>
        model.TypeKind == TypeKind.Class && HasTypeParameter(model.OriginalDefinition) &&
        SymbolEqualityComparer.Default.Equals(model.ContainingAssembly, compilation.Assembly) &&
        IsAccessible(model, compilation, compilation.Assembly);

    private static bool CanGenerateClosedNested(IPropertySymbol property, Compilation compilation)
    {
        if (HasRowMetadata(property)) return false;
        foreach (var (requested, _) in ClosedSchemaRequests(compilation))
        {
            if (requested is not INamedTypeSymbol model ||
                !SymbolEqualityComparer.Default.Equals(model.OriginalDefinition, property.ContainingType.OriginalDefinition) ||
                !IsClosedModel(model, compilation)) continue;
            foreach (var closed in model.GetMembers(property.Name).OfType<IPropertySymbol>())
            {
                if (!SymbolEqualityComparer.Default.Equals(closed.OriginalDefinition, property.OriginalDefinition)) continue;
                if (IsScalar(closed.Type) || (ListElement(closed.Type) is { } element && IsScalar(element)) ||
                    (RootGraphType(closed.Type) is { } child && CanGenerateNested(closed, child, compilation, compilation.Assembly))) return true;
            }
        }
        return false;
    }

    private static void GenerateClosedSchemas(SourceProductionContext context, Compilation compilation)
    {
        var seen = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var (requested, attribute) in ClosedSchemaRequests(compilation))
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (!seen.Add(requested)) continue;
            var location = attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation();
            if (requested is not INamedTypeSymbol model || !IsClosedModel(model, compilation))
            {
                context.ReportDiagnostic(Diagnostic.Create(InvalidClosedSchema, location, requested.ToDisplayString(),
                    "select an accessible closed generic class declared in this assembly"));
                continue;
            }
            foreach (var property in model.GetMembers().OfType<IPropertySymbol>())
            {
                if (property.PartialDefinitionPart is not null || !HasBind(property) || HasRowMetadata(property)) continue;
                if (IsReadable(property) && (IsScalar(property.Type) || (ListElement(property.Type) is { } element && IsScalar(element)))) continue;
                if (IsReadable(property) && RootGraphType(property.Type) is { } child && CanGenerateNested(property, child, compilation, compilation.Assembly))
                    EmitNestedRegistration(context, property, child, null);
                else
                    context.ReportDiagnostic(Diagnostic.Create(InvalidClosedSchema, location, model.ToDisplayString(),
                        $"'{property.Name}' requires a supported public [RmlBind] property type or an explicit RmlStructure schema"));
            }
        }
    }
}
