using System.Diagnostics.Metrics;

namespace Beskar.Localization.Telemetry;

/// <summary>
/// NativeAOT-safe OpenTelemetry-compatible <see cref="Meter"/> counters for Beskar.Localization operations.
/// </summary>
public sealed class LocalizationMetrics : IDisposable
{
   /// <summary>Standard meter name (<c>"Beskar.Localization"</c>).</summary>
   public const string MeterName = "Beskar.Localization";

   private readonly Meter _meter;
   private readonly Counter<long> _lookupHits;
   private readonly Counter<long> _overrideHits;
   private readonly Counter<long> _missingKeys;
   private readonly Counter<long> _negotiations;

   private long _lookupHitTotal;
   private long _overrideHitTotal;
   private long _missingKeyTotal;
   private long _negotiationTotal;

   /// <summary>Gets total recorded catalog lookup hits.</summary>
   public long LookupHitCount => Volatile.Read(ref _lookupHitTotal);

   /// <summary>Gets total recorded runtime override hits.</summary>
   public long OverrideHitCount => Volatile.Read(ref _overrideHitTotal);

   /// <summary>Gets total recorded missing key lookups.</summary>
   public long MissingKeyCount => Volatile.Read(ref _missingKeyTotal);

   /// <summary>Gets total recorded locale negotiation requests.</summary>
   public long NegotiationCount => Volatile.Read(ref _negotiationTotal);

   /// <summary>Initializes a new <see cref="LocalizationMetrics"/> meter.</summary>
   public LocalizationMetrics(IMeterFactory? meterFactory = null)
   {
      _meter = meterFactory?.Create(MeterName) ?? new Meter(MeterName, "1.0.0");
      _lookupHits = _meter.CreateCounter<long>("beskar.localization.lookups.hit", description: "Resolved localization catalog lookups.");
      _overrideHits = _meter.CreateCounter<long>("beskar.localization.overrides.hit", description: "Runtime localization template override hits.");
      _missingKeys = _meter.CreateCounter<long>("beskar.localization.lookups.missing", description: "Missing localization key lookups.");
      _negotiations = _meter.CreateCounter<long>("beskar.localization.negotiations", description: "Locale negotiations executed.");
   }

   /// <summary>Records a catalog lookup hit.</summary>
   public void RecordLookupHit()
   {
      Interlocked.Increment(ref _lookupHitTotal);
      _lookupHits.Add(1);
   }

   /// <summary>Records a runtime override hit.</summary>
   public void RecordOverrideHit()
   {
      Interlocked.Increment(ref _overrideHitTotal);
      _overrideHits.Add(1);
   }

   /// <summary>Records a missing key lookup.</summary>
   public void RecordMissingKey()
   {
      Interlocked.Increment(ref _missingKeyTotal);
      _missingKeys.Add(1);
   }

   /// <summary>Records a locale negotiation.</summary>
   public void RecordNegotiation()
   {
      Interlocked.Increment(ref _negotiationTotal);
      _negotiations.Add(1);
   }

   /// <inheritdoc />
   public void Dispose()
      => _meter.Dispose();
}
