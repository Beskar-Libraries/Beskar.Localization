using System.Globalization;
using Beskar.Localization.Contracts.Enums;

namespace Beskar.Localization.Contracts.Models;

/// <summary>
/// Zero-boxing discriminated argument payload passed to dynamic localization formatting APIs.
/// </summary>
public readonly struct LocalizationArgument
{
   private readonly string _name;
   private readonly PlaceholderTypeKind _kind;
   private readonly string? _stringValue;
   private readonly long _int64Value;
   private readonly double _doubleValue;
   private readonly decimal _decimalValue;
   private readonly DateTimeOffset _dateTimeOffsetValue;
   private readonly Guid _guidValue;
   private readonly object? _objectValue;

   /// <summary>Gets the placeholder name.</summary>
   public string Name => _name ?? string.Empty;

   /// <summary>Gets the stored argument value classification.</summary>
   public PlaceholderTypeKind Kind => _kind;

   /// <summary>Gets the string value when <see cref="Kind"/> is <see cref="PlaceholderTypeKind.String"/>.</summary>
   public string? StringValue => _stringValue;

   /// <summary>Gets the 64-bit integer value.</summary>
   public long Int64Value => _int64Value;

   /// <summary>Gets the floating-point value.</summary>
   public double DoubleValue => _doubleValue;

   /// <summary>Gets the decimal value.</summary>
   public decimal DecimalValue => _decimalValue;

   /// <summary>Gets the timestamp value.</summary>
   public DateTimeOffset DateTimeOffsetValue => _dateTimeOffsetValue;

   /// <summary>Gets the <see cref="System.DateOnly"/> value when <see cref="Kind"/> is <see cref="PlaceholderTypeKind.DateOnly"/>.</summary>
   public DateOnly DateOnlyValue => System.DateOnly.FromDayNumber((int)_int64Value);

   /// <summary>Gets the <see cref="System.TimeOnly"/> value when <see cref="Kind"/> is <see cref="PlaceholderTypeKind.TimeOnly"/>.</summary>
   public TimeOnly TimeOnlyValue => new(_int64Value);

   /// <summary>Gets the GUID value.</summary>
   public Guid GuidValue => _guidValue;

   /// <summary>Gets the boolean value.</summary>
   public bool BooleanValue => _int64Value != 0;

   /// <summary>Gets the fallback object value when constructed from an arbitrary value.</summary>
   public object? ObjectValue => _objectValue;

   private LocalizationArgument(
      string name,
      PlaceholderTypeKind kind,
      string? stringValue = null,
      long int64Value = 0,
      double doubleValue = 0,
      decimal decimalValue = 0,
      DateTimeOffset dateTimeOffsetValue = default,
      Guid guidValue = default,
      object? objectValue = null)
   {
      _name = name;
      _kind = kind;
      _stringValue = stringValue;
      _int64Value = int64Value;
      _doubleValue = doubleValue;
      _decimalValue = decimalValue;
      _dateTimeOffsetValue = dateTimeOffsetValue;
      _guidValue = guidValue;
      _objectValue = objectValue;
   }

   /// <summary>Creates a string argument without boxing.</summary>
   public static LocalizationArgument String(string name, string? value)
      => new(name, PlaceholderTypeKind.String, stringValue: value ?? string.Empty);

   /// <summary>Creates a 32-bit integer argument without boxing.</summary>
   public static LocalizationArgument Int32(string name, int value)
      => new(name, PlaceholderTypeKind.Int32, int64Value: value, doubleValue: value, decimalValue: value);

   /// <summary>Creates a 64-bit integer argument without boxing.</summary>
   public static LocalizationArgument Int64(string name, long value)
      => new(name, PlaceholderTypeKind.Int64, int64Value: value, doubleValue: value, decimalValue: value);

   /// <summary>Creates a floating-point argument without boxing.</summary>
   public static LocalizationArgument Double(string name, double value)
      => new(name, PlaceholderTypeKind.Double, doubleValue: value);

   /// <summary>Creates a decimal argument without boxing.</summary>
   public static LocalizationArgument Decimal(string name, decimal value)
      => new(name, PlaceholderTypeKind.Decimal, doubleValue: (double)value, decimalValue: value);

   /// <summary>Creates a <see cref="System.DateTime"/> argument without boxing, safely preserving UTC, local, and unspecified kinds.</summary>
   public static LocalizationArgument DateTime(string name, DateTime value)
      => new(name, PlaceholderTypeKind.DateTime, dateTimeOffsetValue: new DateTimeOffset(System.DateTime.SpecifyKind(value, DateTimeKind.Unspecified), TimeSpan.Zero));

   /// <summary>Creates a <see cref="System.DateTimeOffset"/> argument without boxing.</summary>
   public static LocalizationArgument DateTimeOffset(string name, DateTimeOffset value)
      => new(name, PlaceholderTypeKind.DateTimeOffset, dateTimeOffsetValue: value);

   /// <summary>Creates a <see cref="System.DateOnly"/> argument without boxing.</summary>
   public static LocalizationArgument DateOnly(string name, DateOnly value)
      => new(name, PlaceholderTypeKind.DateOnly, int64Value: value.DayNumber);

   /// <summary>Creates a <see cref="System.TimeOnly"/> argument without boxing.</summary>
   public static LocalizationArgument TimeOnly(string name, TimeOnly value)
      => new(name, PlaceholderTypeKind.TimeOnly, int64Value: value.Ticks);

   /// <summary>Creates a <see cref="System.Guid"/> argument without boxing.</summary>
   public static LocalizationArgument Guid(string name, Guid value)
      => new(name, PlaceholderTypeKind.Guid, guidValue: value);

   /// <summary>Creates a boolean argument without boxing.</summary>
   public static LocalizationArgument Boolean(string name, bool value)
      => new(name, PlaceholderTypeKind.Boolean, int64Value: value ? 1 : 0);

   /// <summary>Creates an argument from an arbitrary boxed object value.</summary>
   public static LocalizationArgument FromObject(string name, object? value)
      => value switch
      {
         null => String(name, string.Empty),
         string s => String(name, s),
         int i => Int32(name, i),
         long l => Int64(name, l),
         double d => Double(name, d),
         float f => Double(name, f),
         decimal m => Decimal(name, m),
         DateTimeOffset dto => DateTimeOffset(name, dto),
         DateTime dt => DateTime(name, dt),
         DateOnly dateOnly => DateOnly(name, dateOnly),
         TimeOnly timeOnly => TimeOnly(name, timeOnly),
         Guid g => Guid(name, g),
         bool b => Boolean(name, b),
         _ => new LocalizationArgument(name, PlaceholderTypeKind.String, stringValue: Convert.ToString(value, CultureInfo.InvariantCulture), objectValue: value)
      };

   /// <summary>Attempts to extract <see cref="PluralOperands"/> from this argument.</summary>
   public bool TryGetPluralOperands(out PluralOperands operands)
   {
      switch (_kind)
      {
         case PlaceholderTypeKind.Int32:
            operands = PluralOperands.FromInt32((int)_int64Value);
            return true;

         case PlaceholderTypeKind.Int64:
            operands = PluralOperands.FromInt64(_int64Value);
            return true;

         case PlaceholderTypeKind.Decimal:
            operands = PluralOperands.FromDecimal(_decimalValue);
            return true;

         case PlaceholderTypeKind.Double:
            operands = PluralOperands.FromDouble(_doubleValue);
            return true;

         case PlaceholderTypeKind.String when _stringValue is not null:
            return PluralOperands.TryParse(_stringValue.AsSpan(), out operands);

         default:
            operands = default;
            return false;
      }
   }

   /// <summary>Attempts to extract a numeric value as <see cref="double"/> for exact plural equality checks.</summary>
   public bool TryGetDouble(out double value)
   {
      switch (_kind)
      {
         case PlaceholderTypeKind.Int32:
         case PlaceholderTypeKind.Int64:
            value = _int64Value;
            return true;

         case PlaceholderTypeKind.Decimal:
            value = (double)_decimalValue;
            return true;

         case PlaceholderTypeKind.Double:
            value = _doubleValue;
            return true;

         case PlaceholderTypeKind.String when _stringValue is not null:
            return double.TryParse(_stringValue.AsSpan(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

         default:
            value = 0;
            return false;
      }
   }
}
