using System.Buffers;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Models;

namespace Beskar.Localization.Contracts.Interfaces;

/// <summary>
/// High-level localization formatter combining registered compiled catalogs, optional runtime overrides, escaping, and pseudo-localization.
/// </summary>
public interface ILocalizationFormatter
{
   /// <summary>Writes the localized message for <paramref name="key"/> into <paramref name="writer"/>.</summary>
   public bool TryWrite(
      ReadOnlySpan<char> locale,
      ReadOnlySpan<char> key,
      ReadOnlySpan<LocalizationArgument> arguments,
      IBufferWriter<char> writer,
      TextEscapeMode escapeMode = TextEscapeMode.None,
      ReadOnlySpan<char> scopeId = default);

   /// <summary>Writes the localized UTF-8 message for <paramref name="key"/> into <paramref name="writer"/>.</summary>
   public bool TryWriteUtf8(
      ReadOnlySpan<char> locale,
      ReadOnlySpan<char> key,
      ReadOnlySpan<LocalizationArgument> arguments,
      IBufferWriter<byte> writer,
      TextEscapeMode escapeMode = TextEscapeMode.None,
      ReadOnlySpan<char> scopeId = default);

   /// <summary>Formats <paramref name="message"/> in <paramref name="locale"/> into a string.</summary>
   public string Format(
      ReadOnlySpan<char> locale,
      in LocalizedMessage message,
      TextEscapeMode escapeMode = TextEscapeMode.None,
      ReadOnlySpan<char> scopeId = default);

   /// <summary>Formats <paramref name="key"/> with optional arguments in <paramref name="locale"/> into a string.</summary>
   public string Format(
      ReadOnlySpan<char> locale,
      ReadOnlySpan<char> key,
      ReadOnlySpan<LocalizationArgument> arguments = default,
      TextEscapeMode escapeMode = TextEscapeMode.None,
      ReadOnlySpan<char> scopeId = default);
}
