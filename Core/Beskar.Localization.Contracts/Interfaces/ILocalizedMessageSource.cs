using System.Buffers;
using Beskar.Localization.Contracts.Models;

namespace Beskar.Localization.Contracts.Interfaces;

/// <summary>
/// Lightweight localized message resolution bridge consumed by Validation, Pipelines, Audit, and Pages integrations.
/// </summary>
public interface ILocalizedMessageSource
{
   /// <summary>Gets the default locale of the underlying message source.</summary>
   public LocaleTag DefaultLocale { get; }

   /// <summary>Gets the supported locales exposed by the underlying message source.</summary>
   public IReadOnlyList<LocaleTag> SupportedLocales { get; }

   /// <summary>Writes a localized <see cref="LocalizedMessage"/> directly into <paramref name="writer"/>.</summary>
   public bool TryWriteMessage(ReadOnlySpan<char> locale, in LocalizedMessage message, IBufferWriter<char> writer);

   /// <summary>Writes a localized UTF-8 <see cref="LocalizedMessage"/> directly into <paramref name="writer"/>.</summary>
   public bool TryWriteMessageUtf8(ReadOnlySpan<char> locale, in LocalizedMessage message, IBufferWriter<byte> writer);

   /// <summary>Resolves a <see cref="LocalizedMessage"/> into a localized string.</summary>
   public string ResolveMessage(ReadOnlySpan<char> locale, in LocalizedMessage message);
}
