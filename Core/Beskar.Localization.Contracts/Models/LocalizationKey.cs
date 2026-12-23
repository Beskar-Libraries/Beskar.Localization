using System.Diagnostics.CodeAnalysis;

namespace Beskar.Localization.Contracts.Models;

/// <summary>
/// Strongly-typed localization message key value preventing accidental raw string mixups across Beskar components.
/// </summary>
public readonly struct LocalizationKey(string value) : IEquatable<LocalizationKey>
{
   private readonly string? _value = value;

   /// <summary>Gets the raw localization key text.</summary>
   public string Value => _value ?? string.Empty;

   /// <summary>Gets whether this key is empty.</summary>
   public bool IsEmpty => string.IsNullOrEmpty(_value);

   /// <inheritdoc />
   public bool Equals(LocalizationKey other)
      => string.Equals(Value, other.Value, StringComparison.Ordinal);

   /// <inheritdoc />
   public override bool Equals([NotNullWhen(true)] object? obj)
      => obj is LocalizationKey other && Equals(other);

   /// <inheritdoc />
   public override int GetHashCode()
      => StringComparer.Ordinal.GetHashCode(Value);

   /// <inheritdoc />
   public override string ToString()
      => Value;

   /// <summary>Converts a <see cref="LocalizationKey"/> to its underlying key string.</summary>
   public static implicit operator string(LocalizationKey key)
      => key.Value;

   /// <summary>Converts a <see cref="LocalizationKey"/> to a character span without allocation.</summary>
   public static implicit operator ReadOnlySpan<char>(LocalizationKey key)
      => key.Value.AsSpan();

   /// <summary>Checks equality between two <see cref="LocalizationKey"/> values.</summary>
   public static bool operator ==(LocalizationKey left, LocalizationKey right)
      => left.Equals(right);

   /// <summary>Checks inequality between two <see cref="LocalizationKey"/> values.</summary>
   public static bool operator !=(LocalizationKey left, LocalizationKey right)
      => !left.Equals(right);
}
