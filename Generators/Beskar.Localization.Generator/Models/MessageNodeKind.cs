namespace Beskar.Localization.Generator.Models;

internal enum MessageNodeKind : byte
{
   Literal = 0,
   Placeholder = 1,
   Plural = 2,
   SelectOrdinal = 3,
   Select = 4,
   PluralHash = 5
}
