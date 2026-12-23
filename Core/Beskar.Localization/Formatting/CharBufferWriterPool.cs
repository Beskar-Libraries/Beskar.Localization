using System.Buffers;
using Beskar.Memory.Pools;

namespace Beskar.Localization.Formatting;

/// <summary>
/// Thread-safe pooled <see cref="ArrayBufferWriter{T}"/> provider backed by <see cref="Beskar.Memory.Pools.ObjectPool{T}"/>
/// eliminating intermediate buffer allocations when formatting strings.
/// </summary>
public static class CharBufferWriterPool
{
   private const int DefaultInitialCapacity = 256;
   private const int MaxRetainedCapacity = 4096;

   private static readonly ObjectPool<ArrayBufferWriter<char>> Pool = new(new ObjectPoolOptions<ArrayBufferWriter<char>>
   {
      FactoryFunc = static () => new ArrayBufferWriter<char>(DefaultInitialCapacity),
      ReturnFunc = static writer =>
      {
         writer.ResetWrittenCount();
         return writer.Capacity <= MaxRetainedCapacity;
      },
      MaxSize = 64,
      InitialSize = 4
   });

   /// <summary>Rents a reset <see cref="ArrayBufferWriter{T}"/> from the pool.</summary>
   public static ArrayBufferWriter<char> Rent()
      => Pool.Get(null);

   /// <summary>Returns a rented <see cref="ArrayBufferWriter{T}"/> to the pool.</summary>
   public static void Return(ArrayBufferWriter<char> writer)
      => Pool.Return(writer);
}
