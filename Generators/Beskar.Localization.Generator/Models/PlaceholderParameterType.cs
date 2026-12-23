namespace Beskar.Localization.Generator.Models;

internal enum PlaceholderParameterType : byte
{
   String = 0,
   Int32 = 1,
   Int64 = 2,
   Double = 3,
   Decimal = 4,
   DateTime = 5,
   DateTimeOffset = 6,
   DateOnly = 7,
   TimeOnly = 8,
   Guid = 9,
   Boolean = 10
}
