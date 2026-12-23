using Beskar.Memory.Code.EnumGenerator.Attributes;

namespace Beskar.Localization.Contracts.Enums;

/// <summary>
/// Strongly-typed parameter classification inferred from catalog placeholders and ICU message syntax.
/// </summary>
[FastEnum]
public enum PlaceholderTypeKind : byte
{
   /// <summary>Text parameter emitted as <c>ReadOnlySpan&lt;char&gt;</c> (or UTF-8 span in UTF-8 methods).</summary>
   String = 0,

   /// <summary>32-bit signed integer parameter.</summary>
   Int32 = 1,

   /// <summary>64-bit signed integer parameter.</summary>
   Int64 = 2,

   /// <summary>Double-precision floating-point parameter.</summary>
   Double = 3,

   /// <summary>Decimal parameter ideal for currency and exact numeric quantities.</summary>
   Decimal = 4,

   /// <summary>Date and time value (<see cref="System.DateTime"/>).</summary>
   DateTime = 5,

   /// <summary>Timestamp with UTC offset (<see cref="System.DateTimeOffset"/>).</summary>
   DateTimeOffset = 6,

   /// <summary>Calendar date without time (<see cref="System.DateOnly"/>).</summary>
   DateOnly = 7,

   /// <summary>Time of day without date (<see cref="System.TimeOnly"/>).</summary>
   TimeOnly = 8,

   /// <summary>Globally unique identifier (<see cref="System.Guid"/>).</summary>
   Guid = 9,

   /// <summary>Boolean flag.</summary>
   Boolean = 10,

   /// <summary>Culture-formatted numeric parameter (<c>{x, number}</c>).</summary>
   Number = 11,

   /// <summary>Culture-formatted currency parameter (<c>{x, number, currency}</c>).</summary>
   Currency = 12,

   /// <summary>Culture-formatted percentage parameter (<c>{x, number, percent}</c>).</summary>
   Percent = 13,

   /// <summary>Culture-formatted date parameter (<c>{x, date}</c>).</summary>
   Date = 14,

   /// <summary>Culture-formatted time parameter (<c>{x, time}</c>).</summary>
   Time = 15,

   /// <summary>ICU select selector parameter (<c>{x, select, ...}</c>).</summary>
   Select = 16,

   /// <summary>ICU cardinal plural count parameter (<c>{x, plural, ...}</c>).</summary>
   Plural = 17,

   /// <summary>ICU ordinal plural rank parameter (<c>{x, selectordinal, ...}</c>).</summary>
   SelectOrdinal = 18
}
