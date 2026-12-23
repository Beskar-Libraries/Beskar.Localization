using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Beskar.Localization.Generator.Helpers.Diagnostics;

internal readonly record struct LocationSpec(
   string FilePath,
   TextSpan TextSpan,
   LinePositionSpan LineSpan)
{
   public static LocationSpec? FromLocation(Location? location)
   {
      if (location is null || !location.IsInSource)
      {
         return null;
      }

      var mapped = location.GetLineSpan();

      return new LocationSpec(
         mapped.Path,
         location.SourceSpan,
         mapped.Span);
   }

   public static LocationSpec FromAdditionalFile(string filePath, int line, int column, int startOffset, int length)
   {
      var safeStart = Math.Max(0, startOffset);
      var safeLen = Math.Max(0, length);
      var safeLine = Math.Max(0, line);
      var safeCol = Math.Max(0, column);
      var startPos = new LinePosition(safeLine, safeCol);
      var endPos = new LinePosition(safeLine, safeCol + Math.Max(1, safeLen));

      return new LocationSpec(
         filePath,
         new TextSpan(safeStart, safeLen),
         new LinePositionSpan(startPos, endPos));
   }

   public Location ToLocation()
      => Location.Create(FilePath, TextSpan, LineSpan);
}
