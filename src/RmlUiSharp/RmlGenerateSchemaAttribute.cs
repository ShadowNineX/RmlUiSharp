namespace RmlUiSharp;

/// <summary>Requests a typed schema for a closed generic model declared in this assembly.</summary>
/// <typeparam name="TModel">The closed model type whose nested <see cref="RmlBindAttribute"/> properties are bound.</typeparam>
/// <remarks>Apply this attribute to the assembly once for each closed form used by an attributed data model.</remarks>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class RmlGenerateSchemaAttribute<TModel> : Attribute where TModel : class;
