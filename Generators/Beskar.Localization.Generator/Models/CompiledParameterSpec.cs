namespace Beskar.Localization.Generator.Models;

internal readonly record struct CompiledParameterSpec(
   string Name,
   string CSharpParamName,
   PlaceholderParameterType ParamType,
   bool IsUsedInPlural,
   bool IsUsedInSelect,
   string? DefaultFormat);
