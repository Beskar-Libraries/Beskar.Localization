using System.Buffers;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Formatting;
using Beskar.Localization.Negotiation;
using Beskar.Localization.Telemetry;

namespace Beskar.Localization.Runtime;

/// <summary>
/// Default <see cref="ILocalizationFormatter"/> and <see cref="ILocalizedMessageSource"/> unifying compiled catalogs,
/// runtime overrides, fallback strategies, pseudo-localization, escaping, and observability metrics.
/// </summary>
public sealed class DefaultLocalizationFormatter : ILocalizationFormatter, ILocalizedMessageSource
{
   private readonly ILocalizationCatalogRegistry _registry;
   private readonly ILocalizationOverrideProvider? _overrideProvider;
   private readonly LocalizationFormattingOptions _options;
   private readonly LocalizationMetrics? _metrics;

   /// <inheritdoc />
   public LocaleTag DefaultLocale => _registry.DefaultLocale;

   /// <inheritdoc />
   public IReadOnlyList<LocaleTag> SupportedLocales => _registry.SupportedLocales;

   /// <summary>Initializes a new <see cref="DefaultLocalizationFormatter"/>.</summary>
   public DefaultLocalizationFormatter(
      ILocalizationCatalogRegistry registry,
      LocalizationFormattingOptions? options = null,
      ILocalizationOverrideProvider? overrideProvider = null,
      LocalizationMetrics? metrics = null)
   {
      ArgumentNullException.ThrowIfNull(registry);

      _registry = registry;
      _options = options ?? new LocalizationFormattingOptions();
      _overrideProvider = overrideProvider;
      _metrics = metrics;
   }

   /// <inheritdoc />
   public bool TryWrite(
      ReadOnlySpan<char> locale,
      ReadOnlySpan<char> key,
      ReadOnlySpan<LocalizationArgument> arguments,
      IBufferWriter<char> writer,
      TextEscapeMode escapeMode = TextEscapeMode.None,
      ReadOnlySpan<char> scopeId = default)
   {
      ArgumentNullException.ThrowIfNull(writer);

      var effectiveEscape = escapeMode == TextEscapeMode.None ? _options.EscapeMode : escapeMode;
      var effectiveLocale = locale.IsEmpty ? _registry.DefaultLocale.Canonical.AsSpan() : locale;

      if (_options.EnablePseudoLocalization && PseudoLocalizer.IsPseudoLocale(effectiveLocale))
      {
         return TryWritePseudo(effectiveLocale, key, arguments, writer, effectiveEscape, scopeId);
      }

      if (_overrideProvider is not null && _overrideProvider.TryGetOverride(effectiveLocale, key, scopeId, out var overrideTemplate))
      {
         _metrics?.RecordOverrideHit();
         RuntimeMessageFormatter.Format(overrideTemplate.AsSpan(), effectiveLocale, arguments, writer, effectiveEscape, _options.MaxOutputLength);
         return true;
      }

      if (_registry.TryFindCatalogForKey(key, out var catalog) && catalog is not null)
      {
         if (!TryResolveEffectiveLocaleForCatalog(catalog, effectiveLocale, out var resolvedTag))
         {
            _metrics?.RecordMissingKey();
            return false;
         }

         var resolvedSpan = resolvedTag.Canonical.AsSpan();

         if (effectiveEscape == TextEscapeMode.None)
         {
            if (arguments.IsEmpty && catalog.TryFormat(resolvedSpan, key, writer))
            {
               _metrics?.RecordLookupHit();
               return true;
            }

            if (catalog.TryFormat(resolvedSpan, key, arguments, writer))
            {
               _metrics?.RecordLookupHit();
               return true;
            }
         }
         else if (catalog.TryGetRawTemplate(resolvedSpan, key, out var rawTemplate))
         {
            _metrics?.RecordLookupHit();
            RuntimeMessageFormatter.Format(rawTemplate.AsSpan(), resolvedSpan, arguments, writer, effectiveEscape, _options.MaxOutputLength);
            return true;
         }
      }

      _metrics?.RecordMissingKey();
      return false;
   }

   /// <inheritdoc />
   public bool TryWriteUtf8(
      ReadOnlySpan<char> locale,
      ReadOnlySpan<char> key,
      ReadOnlySpan<LocalizationArgument> arguments,
      IBufferWriter<byte> writer,
      TextEscapeMode escapeMode = TextEscapeMode.None,
      ReadOnlySpan<char> scopeId = default)
   {
      ArgumentNullException.ThrowIfNull(writer);

      var effectiveEscape = escapeMode == TextEscapeMode.None ? _options.EscapeMode : escapeMode;
      var effectiveLocale = locale.IsEmpty ? _registry.DefaultLocale.Canonical.AsSpan() : locale;

      if (_options.EnablePseudoLocalization && PseudoLocalizer.IsPseudoLocale(effectiveLocale))
      {
         var temp = CharBufferWriterPool.Rent();

         try
         {
            if (!TryWritePseudo(effectiveLocale, key, arguments, temp, effectiveEscape, scopeId))
            {
               return false;
            }

            LocalizationBufferWriter.WriteTextUtf8(writer, temp.WrittenSpan, TextEscapeMode.None);
            return true;
         }
         finally
         {
            CharBufferWriterPool.Return(temp);
         }
      }

      if (_overrideProvider is not null && _overrideProvider.TryGetOverride(effectiveLocale, key, scopeId, out var overrideTemplate))
      {
         _metrics?.RecordOverrideHit();
         RuntimeMessageFormatter.FormatUtf8(overrideTemplate.AsSpan(), effectiveLocale, arguments, writer, effectiveEscape, _options.MaxOutputLength);
         return true;
      }

      if (_registry.TryFindCatalogForKey(key, out var catalog) && catalog is not null)
      {
         if (!TryResolveEffectiveLocaleForCatalog(catalog, effectiveLocale, out var resolvedTag))
         {
            _metrics?.RecordMissingKey();
            return false;
         }

         var resolvedSpan = resolvedTag.Canonical.AsSpan();

         if (effectiveEscape == TextEscapeMode.None)
         {
            if (arguments.IsEmpty && catalog.TryFormatUtf8(resolvedSpan, key, writer))
            {
               _metrics?.RecordLookupHit();
               return true;
            }

            if (catalog.TryFormatUtf8(resolvedSpan, key, arguments, writer))
            {
               _metrics?.RecordLookupHit();
               return true;
            }
         }
         else if (catalog.TryGetRawTemplate(resolvedSpan, key, out var rawTemplate))
         {
            _metrics?.RecordLookupHit();
            RuntimeMessageFormatter.FormatUtf8(rawTemplate.AsSpan(), resolvedSpan, arguments, writer, effectiveEscape, _options.MaxOutputLength);
            return true;
         }
      }

      _metrics?.RecordMissingKey();
      return false;
   }

   /// <inheritdoc />
   public string Format(
      ReadOnlySpan<char> locale,
      in LocalizedMessage message,
      TextEscapeMode escapeMode = TextEscapeMode.None,
      ReadOnlySpan<char> scopeId = default)
   {
      var args = message.Arguments is null ? [] : message.Arguments.AsSpan();
      var temp = CharBufferWriterPool.Rent();

      try
      {
         if (TryWrite(locale, message.Key.Value.AsSpan(), args, temp, escapeMode, scopeId))
         {
            return new string(temp.WrittenSpan);
         }
      }
      finally
      {
         CharBufferWriterPool.Return(temp);
      }

      if (!string.IsNullOrEmpty(message.DefaultText))
      {
         var effectiveEscape = escapeMode == TextEscapeMode.None ? _options.EscapeMode : escapeMode;

         if (args.IsEmpty
            && effectiveEscape == TextEscapeMode.None
            && message.DefaultText.Length <= _options.MaxOutputLength
            && message.DefaultText.AsSpan().IndexOfAny('{', '}') < 0)
         {
            return message.DefaultText;
         }

         return RuntimeMessageFormatter.FormatToString(
            message.DefaultText.AsSpan(),
            locale,
            args,
            effectiveEscape,
            _options.MaxOutputLength);
      }

      return ApplyMissingKeyBehavior(message.Key.Value);
   }

   /// <inheritdoc />
   public string Format(
      ReadOnlySpan<char> locale,
      ReadOnlySpan<char> key,
      ReadOnlySpan<LocalizationArgument> arguments = default,
      TextEscapeMode escapeMode = TextEscapeMode.None,
      ReadOnlySpan<char> scopeId = default)
   {
      var temp = CharBufferWriterPool.Rent();

      try
      {
         if (TryWrite(locale, key, arguments, temp, escapeMode, scopeId))
         {
            return new string(temp.WrittenSpan);
         }
      }
      finally
      {
         CharBufferWriterPool.Return(temp);
      }

      return ApplyMissingKeyBehavior(key.ToString());
   }

   /// <inheritdoc />
   public bool TryWriteMessage(ReadOnlySpan<char> locale, in LocalizedMessage message, IBufferWriter<char> writer)
   {
      var args = message.Arguments is null ? [] : message.Arguments.AsSpan();

      if (TryWrite(locale, message.Key.Value.AsSpan(), args, writer))
      {
         return true;
      }

      if (!string.IsNullOrEmpty(message.DefaultText))
      {
         RuntimeMessageFormatter.Format(message.DefaultText.AsSpan(), locale, args, writer, _options.EscapeMode, _options.MaxOutputLength);
         return true;
      }

      return false;
   }

   /// <inheritdoc />
   public bool TryWriteMessageUtf8(ReadOnlySpan<char> locale, in LocalizedMessage message, IBufferWriter<byte> writer)
   {
      var args = message.Arguments is null ? [] : message.Arguments.AsSpan();

      if (TryWriteUtf8(locale, message.Key.Value.AsSpan(), args, writer))
      {
         return true;
      }

      if (!string.IsNullOrEmpty(message.DefaultText))
      {
         RuntimeMessageFormatter.FormatUtf8(message.DefaultText.AsSpan(), locale, args, writer, _options.EscapeMode, _options.MaxOutputLength);
         return true;
      }

      return false;
   }

   /// <inheritdoc />
   public string ResolveMessage(ReadOnlySpan<char> locale, in LocalizedMessage message)
      => Format(locale, message);

   private bool TryResolveEffectiveLocaleForCatalog(
      ILocalizationCatalog catalog,
      ReadOnlySpan<char> requestedLocale,
      out LocaleTag resolvedTag)
   {
      switch (_options.FallbackStrategy)
      {
         case LocaleFallbackStrategy.Strict:
            if (catalog.ContainsLocale(requestedLocale))
            {
               resolvedTag = catalog.ResolveLocale(requestedLocale);
               return true;
            }

            resolvedTag = default;
            return false;

         case LocaleFallbackStrategy.ExactOrDefault:
            resolvedTag = catalog.ContainsLocale(requestedLocale)
               ? catalog.ResolveLocale(requestedLocale)
               : catalog.DefaultLocale;
            return true;

         case LocaleFallbackStrategy.ParentOnly:
            var supported = catalog.SupportedLocales;
            var supportedArr = supported as LocaleTag[] ?? [.. supported];

            if (AcceptLanguageNegotiator.TryResolveLocale(requestedLocale, supportedArr, out resolvedTag))
            {
               return true;
            }

            resolvedTag = default;
            return false;

         default:
            resolvedTag = catalog.ResolveLocale(requestedLocale);
            return true;
      }
   }

   private bool TryWritePseudo(
      ReadOnlySpan<char> pseudoLocale,
      ReadOnlySpan<char> key,
      ReadOnlySpan<LocalizationArgument> arguments,
      IBufferWriter<char> writer,
      TextEscapeMode escapeMode,
      ReadOnlySpan<char> scopeId)
   {
      var temp = CharBufferWriterPool.Rent();

      try
      {
         var defaultTag = _registry.DefaultLocale.Canonical.AsSpan();
         var resolved = false;

         if (_overrideProvider is not null && _overrideProvider.TryGetOverride(defaultTag, key, scopeId, out var overrideTemplate))
         {
            RuntimeMessageFormatter.Format(overrideTemplate.AsSpan(), defaultTag, arguments, temp, TextEscapeMode.None, _options.MaxOutputLength);
            resolved = true;
         }
         else if (_registry.TryFindCatalogForKey(key, out var catalog) && catalog is not null)
         {
            resolved = arguments.IsEmpty
               ? catalog.TryFormat(defaultTag, key, temp)
               : catalog.TryFormat(defaultTag, key, arguments, temp);
         }

         if (!resolved)
         {
            _metrics?.RecordMissingKey();
            return false;
         }

         _metrics?.RecordLookupHit();
         var isRtl = PseudoLocalizer.IsMirroredPseudoLocale(pseudoLocale);

         if (escapeMode == TextEscapeMode.None)
         {
            PseudoLocalizer.WritePseudoLocalized(
               writer,
               temp.WrittenSpan,
               rightToLeft: isRtl,
               preservePlaceholders: false);
            return true;
         }

         var pseudoBuffer = CharBufferWriterPool.Rent();

         try
         {
            PseudoLocalizer.WritePseudoLocalized(
               pseudoBuffer,
               temp.WrittenSpan,
               rightToLeft: isRtl,
               preservePlaceholders: false);

            LocalizationBufferWriter.WriteText(writer, pseudoBuffer.WrittenSpan, escapeMode);
            return true;
         }
         finally
         {
            CharBufferWriterPool.Return(pseudoBuffer);
         }
      }
      finally
      {
         CharBufferWriterPool.Return(temp);
      }
   }

   private string ApplyMissingKeyBehavior(string key)
      => _options.MissingKeyBehavior switch
      {
         MissingKeyBehavior.ReturnBracketedKey => $"[{key}]",
         MissingKeyBehavior.Throw => throw new KeyNotFoundException($"Localization key '{key}' was not found in any registered catalog."),
         _ => key
      };
}
