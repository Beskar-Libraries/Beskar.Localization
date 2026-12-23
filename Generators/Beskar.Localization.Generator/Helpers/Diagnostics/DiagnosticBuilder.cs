using Beskar.Localization.Generator.Helpers.Memory;
using Microsoft.CodeAnalysis;

namespace Beskar.Localization.Generator.Helpers.Diagnostics;

internal sealed class DiagnosticBuilder<T>(int initialCapacity = 8) : IDisposable
   where T : new()
{
   private readonly List<DiagnosticSpec> _diagnostics = new(initialCapacity);
   private bool _isDisposed;

   public bool HasErrors { get; private set; }

   public static DiagnosticBuilder<T> Create(int initialCapacity = 8)
      => new(initialCapacity);

   public static MaybeSpec<T> CreateEmpty()
      => new(false, new T(), []);

   public DiagnosticBuilder<T> Add(
      string diagnosticId,
      LocationSpec? location,
      DiagnosticSeverity? severityOverride,
      params string[] arguments)
   {
      if (_isDisposed)
      {
         throw new ObjectDisposedException(nameof(DiagnosticBuilder<T>));
      }

      if (severityOverride == DiagnosticSeverity.Hidden)
      {
         return this;
      }

      if (severityOverride is null or DiagnosticSeverity.Error)
      {
         HasErrors = true;
      }

      _diagnostics.Add(new DiagnosticSpec(
         diagnosticId,
         new SequenceArray<string>(arguments),
         location,
         severityOverride));

      return this;
   }

   public DiagnosticBuilder<T> AddWarning(string diagnosticId, LocationSpec? location, params string[] arguments)
   {
      if (_isDisposed)
      {
         throw new ObjectDisposedException(nameof(DiagnosticBuilder<T>));
      }

      _diagnostics.Add(new DiagnosticSpec(
         diagnosticId,
         new SequenceArray<string>(arguments),
         location,
         DiagnosticSeverity.Warning));

      return this;
   }

   public DiagnosticBuilder<T> AddRange(SequenceArray<DiagnosticSpec> specs)
   {
      var items = specs.Array;

      for (var i = 0; i < items.Length; i++)
      {
         _diagnostics.Add(items[i]);

         if (items[i].SeverityOverride is null or DiagnosticSeverity.Error)
         {
            HasErrors = true;
         }
      }

      return this;
   }

   public MaybeSpec<T> Build()
   {
      var diagnostics = _diagnostics.Count == 0
         ? new SequenceArray<DiagnosticSpec>([])
         : new SequenceArray<DiagnosticSpec>(_diagnostics.ToArray());

      return new MaybeSpec<T>(false, new T(), diagnostics);
   }

   public MaybeSpec<T> Build(T value)
   {
      var diagnostics = _diagnostics.Count == 0
         ? new SequenceArray<DiagnosticSpec>([])
         : new SequenceArray<DiagnosticSpec>(_diagnostics.ToArray());

      return new MaybeSpec<T>(true, value, diagnostics);
   }

   public void Dispose()
   {
      if (_isDisposed)
      {
         return;
      }

      _diagnostics.Clear();
      _isDisposed = true;
   }
}
