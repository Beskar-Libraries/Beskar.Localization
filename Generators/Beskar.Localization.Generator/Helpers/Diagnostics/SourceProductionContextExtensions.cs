using Beskar.Localization.Generator.Helpers.Memory;
using Microsoft.CodeAnalysis;

namespace Beskar.Localization.Generator.Helpers.Diagnostics;

internal static class SourceProductionContextExtensions
{
   extension(SourceProductionContext context)
   {
      public void DispatchDiagnostics(
         Dictionary<string, DiagnosticDescriptor> descriptors,
         SequenceArray<DiagnosticSpec> diagnosticsSpec)
      {
         var diagnostics = diagnosticsSpec.Array;

         if (diagnostics.Length == 0)
         {
            return;
         }

         for (var i = 0; i < diagnostics.Length; i++)
         {
            var spec = diagnostics[i];

            if (!descriptors.TryGetValue(spec.DiagnosticId, out var descriptor))
            {
               continue;
            }

            if (spec.SeverityOverride == DiagnosticSeverity.Hidden)
            {
               continue;
            }

            if (spec.SeverityOverride is { } overrideSeverity && overrideSeverity != descriptor.DefaultSeverity)
            {
               descriptor = new DiagnosticDescriptor(
                  descriptor.Id,
                  descriptor.Title,
                  descriptor.MessageFormat,
                  descriptor.Category,
                  overrideSeverity,
                  descriptor.IsEnabledByDefault,
                  descriptor.Description);
            }

            var rawArgs = spec.Arguments.Array;
            var args = rawArgs.Length == 0 ? [] : new object[rawArgs.Length];

            for (var j = 0; j < rawArgs.Length; j++)
            {
               args[j] = rawArgs[j];
            }

            var location = spec.Location?.ToLocation() ?? Location.None;
            context.ReportDiagnostic(Diagnostic.Create(descriptor, location, args));
         }
      }
   }
}
