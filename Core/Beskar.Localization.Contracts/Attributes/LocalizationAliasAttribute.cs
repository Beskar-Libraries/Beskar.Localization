namespace Beskar.Localization.Contracts.Attributes;

/// <summary>
/// Maps an incoming BCP-47 locale tag alias (for example, <c>zh-CN</c>) directly to a canonical locale in the catalog (for example, <c>zh-Hans</c>).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = true, Inherited = false)]
public sealed class LocalizationAliasAttribute(string alias, string targetLocale) : Attribute
{
   /// <summary>Gets the incoming BCP-47 alias tag.</summary>
   public string Alias { get; } = alias;

   /// <summary>Gets the canonical target locale tag present in the catalog.</summary>
   public string TargetLocale { get; } = targetLocale;
}
