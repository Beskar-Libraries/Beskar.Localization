using System.Text;
using Beskar.Audit.Contracts.Interfaces;

namespace Beskar.Localization.Adapters.Tests.Fixtures;

internal sealed class StubAuditUpcasterPipeline(string upgradedPayloadJson) : IAuditUpcasterPipeline
{
   public int UpcastCallCount { get; private set; }

   public ReadOnlyMemory<byte> Upcast(
      string eventCode,
      int currentVersion,
      int targetVersion,
      ReadOnlyMemory<byte> utf8Json)
   {
      UpcastCallCount++;
      return Encoding.UTF8.GetBytes(upgradedPayloadJson);
   }
}
