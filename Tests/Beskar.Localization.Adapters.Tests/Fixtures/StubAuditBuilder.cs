using Beskar.Audit.Contracts.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Beskar.Localization.Adapters.Tests.Fixtures;

internal sealed class StubAuditBuilder(IServiceCollection services) : IAuditBuilder
{
   public IServiceCollection Services { get; } = services;
}
