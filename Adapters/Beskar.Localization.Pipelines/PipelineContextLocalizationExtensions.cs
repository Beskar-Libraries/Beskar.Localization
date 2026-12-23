using System.Globalization;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Runtime;
using Beskar.Pipelines.Contracts.Models;

namespace Beskar.Localization.Pipelines;

/// <summary>
/// C# 14 extension members bridging <see cref="PipelineContext"/> with <see cref="LocaleTag"/> and <see cref="ILocalizationContext"/>.
/// </summary>
public static class PipelineContextLocalizationExtensions
{
   extension(PipelineContext context)
   {
      /// <summary>Parses <see cref="PipelineContext.Language"/> into a canonical <see cref="LocaleTag"/>, falling back to <see cref="LocaleTag.English"/>.</summary>
      public LocaleTag GetLocaleTag()
      {
         ArgumentNullException.ThrowIfNull(context);

         return LocaleTag.TryParse(context.Language.AsSpan(), CultureInfo.InvariantCulture, out var tag)
            ? tag
            : LocaleTag.English;
      }

      /// <summary>Creates an <see cref="ILocalizationContext"/> snapshot from <see cref="PipelineContext.Language"/>.</summary>
      public ILocalizationContext ToLocalizationContext(string? scopeId = null)
      {
         ArgumentNullException.ThrowIfNull(context);

         var tag = context.GetLocaleTag();
         return new LocalizationContext(tag, scopeId);
      }
   }
}
