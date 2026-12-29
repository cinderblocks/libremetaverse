using MessagePack;
using SerializerFoundation;
using System;

namespace LibreMetaverse.Formatters
{
    /// <summary>
    /// Compatibility placeholder for the pre-4.x <c>UUIDFormatter</c> class, which implemented
    /// MessagePack 3's single-type-parameter <c>IMessagePackFormatter&lt;UUID&gt;</c> - an
    /// interface that no longer exists under MessagePack 4. The real formatter is now
    /// <see cref="UUIDFormatter{TWriteBuffer, TReadBuffer}"/>, registered through
    /// <see cref="UUIDFormatterFactory"/>; this empty type exists only so the old non-generic
    /// name still resolves for anything compiled against an older LibreMetaverse
    /// (see TypeForwardingTests.EveryPublicTypeOf318_StillLoadsFromLibreMetaverse).
    /// </summary>
    [Obsolete("Use UUIDFormatterFactory.Instance with a MessagePackFormatterResolver instead.")]
    public sealed class UUIDFormatter
    {
    }

    public struct UUIDFormatter<TWriteBuffer, TReadBuffer> : IMessagePackFormatter<TWriteBuffer, TReadBuffer, UUID>
        where TWriteBuffer : struct, IWriteBuffer
        where TReadBuffer : struct, IReadBuffer
    {
        public void Initialize(MessagePackFormatterResolver resolver)
        {
        }

        public void Serialize(ref TWriteBuffer buffer, ref SerializeState state, UUID value)
        {
            buffer.WriteBinary(value.GetBytes());
        }

        public void Deserialize(ref TReadBuffer buffer, ref DeserializeState state, ref UUID value)
        {
            var bytes = buffer.ReadBinary();
            if (bytes == null)
            {
                throw new MessagePackSerializationException("Invalid UUID");
            }

            value = new UUID(bytes, 0);
        }
    }

    // The AOT-safe generic CreateFormatter<TWriteBuffer, TReadBuffer> overload MessagePack's
    // own generator prefers isn't a uniform target across our TFMs: it doesn't exist at all on
    // net481/netstandard2.1/net8.0, and on net9.0/net10.0 its type parameters use C# 13's
    // "allows ref struct" - a constraint this struct would also need to declare, which is real
    // behavioral surface, not just syntax, and this library isn't a Native AOT app that needs
    // it. The reflection-based Type overload below (MakeGenericType/Activator.CreateInstance)
    // is correct, just not AOT-safe, on every TFM we target.
#pragma warning disable MsgPack102, IL2071, IL3050
    public sealed class UUIDFormatterFactory : MessagePackFormatterFactory
    {
        public static readonly UUIDFormatterFactory Instance = new UUIDFormatterFactory();

        public override object? CreateFormatter(Type writeBufferType, Type readBufferType, Type valueType)
        {
            if (valueType != typeof(UUID))
            {
                return null;
            }

            var formatterType = typeof(UUIDFormatter<,>).MakeGenericType(writeBufferType, readBufferType);
            return Activator.CreateInstance(formatterType);
        }
    }
#pragma warning restore MsgPack102, IL2071, IL3050
}
