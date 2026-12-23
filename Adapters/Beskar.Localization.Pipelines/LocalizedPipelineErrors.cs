using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Pipelines.Contracts.Models;

namespace Beskar.Localization.Pipelines;

/// <summary>
/// Factory helpers creating localized <see cref="PipelineError"/> values directly from <see cref="ILocalizationFormatter"/>
/// without argument boxing or magic-string boilerplate.
/// </summary>
public static class LocalizedPipelineErrors
{
   /// <summary>Creates a localized validation <see cref="PipelineError"/>.</summary>
   public static PipelineError Validation(
      ILocalizationFormatter formatter,
      ReadOnlySpan<char> locale,
      string code,
      ReadOnlySpan<char> messageKey,
      ReadOnlySpan<LocalizationArgument> arguments = default,
      ReadOnlySpan<char> scopeId = default)
   {
      ArgumentNullException.ThrowIfNull(formatter);
      return PipelineError.Validation(code, formatter.Format(locale, messageKey, arguments, scopeId: scopeId));
   }

   /// <summary>Creates a localized unauthorized <see cref="PipelineError"/>.</summary>
   public static PipelineError Unauthorized(
      ILocalizationFormatter formatter,
      ReadOnlySpan<char> locale,
      string code,
      ReadOnlySpan<char> messageKey,
      ReadOnlySpan<LocalizationArgument> arguments = default,
      ReadOnlySpan<char> scopeId = default)
   {
      ArgumentNullException.ThrowIfNull(formatter);
      return PipelineError.Unauthorized(code, formatter.Format(locale, messageKey, arguments, scopeId: scopeId));
   }

   /// <summary>Creates a localized forbidden <see cref="PipelineError"/>.</summary>
   public static PipelineError Forbidden(
      ILocalizationFormatter formatter,
      ReadOnlySpan<char> locale,
      string code,
      ReadOnlySpan<char> messageKey,
      ReadOnlySpan<LocalizationArgument> arguments = default,
      ReadOnlySpan<char> scopeId = default)
   {
      ArgumentNullException.ThrowIfNull(formatter);
      return PipelineError.Forbidden(code, formatter.Format(locale, messageKey, arguments, scopeId: scopeId));
   }

   /// <summary>Creates a localized not-found <see cref="PipelineError"/>.</summary>
   public static PipelineError NotFound(
      ILocalizationFormatter formatter,
      ReadOnlySpan<char> locale,
      string code,
      ReadOnlySpan<char> messageKey,
      ReadOnlySpan<LocalizationArgument> arguments = default,
      ReadOnlySpan<char> scopeId = default)
   {
      ArgumentNullException.ThrowIfNull(formatter);
      return PipelineError.NotFound(code, formatter.Format(locale, messageKey, arguments, scopeId: scopeId));
   }

   /// <summary>Creates a localized conflict <see cref="PipelineError"/>.</summary>
   public static PipelineError Conflict(
      ILocalizationFormatter formatter,
      ReadOnlySpan<char> locale,
      string code,
      ReadOnlySpan<char> messageKey,
      ReadOnlySpan<LocalizationArgument> arguments = default,
      ReadOnlySpan<char> scopeId = default)
   {
      ArgumentNullException.ThrowIfNull(formatter);
      return PipelineError.Conflict(code, formatter.Format(locale, messageKey, arguments, scopeId: scopeId));
   }

   /// <summary>Creates a localized rate-limited <see cref="PipelineError"/>.</summary>
   public static PipelineError RateLimited(
      ILocalizationFormatter formatter,
      ReadOnlySpan<char> locale,
      string code,
      ReadOnlySpan<char> messageKey,
      int retryAfterSeconds,
      ReadOnlySpan<LocalizationArgument> arguments = default,
      ReadOnlySpan<char> scopeId = default)
   {
      ArgumentNullException.ThrowIfNull(formatter);
      return PipelineError.RateLimited(code, formatter.Format(locale, messageKey, arguments, scopeId: scopeId), retryAfterSeconds);
   }

   /// <summary>Creates a localized service-unavailable <see cref="PipelineError"/>.</summary>
   public static PipelineError Unavailable(
      ILocalizationFormatter formatter,
      ReadOnlySpan<char> locale,
      string code,
      ReadOnlySpan<char> messageKey,
      int? retryAfterSeconds = null,
      ReadOnlySpan<LocalizationArgument> arguments = default,
      ReadOnlySpan<char> scopeId = default)
   {
      ArgumentNullException.ThrowIfNull(formatter);
      return PipelineError.Unavailable(code, formatter.Format(locale, messageKey, arguments, scopeId: scopeId), retryAfterSeconds);
   }

   /// <summary>Creates a localized unexpected <see cref="PipelineError"/>.</summary>
   public static PipelineError Unexpected(
      ILocalizationFormatter formatter,
      ReadOnlySpan<char> locale,
      string code,
      ReadOnlySpan<char> messageKey,
      ReadOnlySpan<LocalizationArgument> arguments = default,
      ReadOnlySpan<char> scopeId = default)
   {
      ArgumentNullException.ThrowIfNull(formatter);
      return PipelineError.Unexpected(code, formatter.Format(locale, messageKey, arguments, scopeId: scopeId));
   }
}
