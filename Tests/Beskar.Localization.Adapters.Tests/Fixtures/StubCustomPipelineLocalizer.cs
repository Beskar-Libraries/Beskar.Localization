using Beskar.Pipelines.Contracts.Interfaces;

namespace Beskar.Localization.Adapters.Tests.Fixtures;

internal sealed class StubCustomPipelineLocalizer(string prefix) : IPipelineLocalizer
{
   public int CallCount { get; private set; }

   public string GetString(string language, string key)
   {
      CallCount++;
      return $"{prefix}:{language}:{key}";
   }
}
