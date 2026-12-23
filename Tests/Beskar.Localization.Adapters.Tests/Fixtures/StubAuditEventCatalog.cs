using Beskar.Audit.Contracts.Interfaces;
using Beskar.Audit.Contracts.Models;

namespace Beskar.Localization.Adapters.Tests.Fixtures;

internal sealed class StubAuditEventCatalog(IReadOnlyList<AuditEventDescriptor> events) : IAuditEventCatalog
{
   public IReadOnlyList<AuditEventDescriptor> Events { get; } = events;

   public IReadOnlyList<string> SupportedLanguages { get; } = ["en", "de"];

   public string DefaultLanguage => "en";

   public bool TryGetDescriptor(string eventCode, out AuditEventDescriptor? descriptor)
   {
      for (var i = 0; i < Events.Count; i++)
      {
         if (Events[i].EventCode == eventCode)
         {
            descriptor = Events[i];
            return true;
         }
      }

      descriptor = null;
      return false;
   }

   public string? FormatRecord(
      AuditRecord record,
      string? language = null,
      IAuditRedactor? redactor = null,
      IAuditPersonalDataProtector? protector = null,
      IAuditUpcasterPipeline? upcasters = null)
      => record.Message;

   public AuditTranslationCoverage GetTranslationCoverage(string language)
      => new(language, Events.Count, Events.Count, []);
}
