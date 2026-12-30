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
#if NET9_0_OR_GREATER
        // MessagePack's net9.0+ assembly writes through SerializerFoundation.BufferWriterWriteBuffer,
        // which is a genuine ref struct (confirmed via reflection: IsByRefLike == true) - without
        // "allows ref struct" here, this type simply cannot be constructed with that buffer type,
        // reflectively or otherwise (CLR generic constraint validation rejects it outright).
        where TWriteBuffer : struct, IWriteBuffer, allows ref struct
        where TReadBuffer : struct, IReadBuffer, allows ref struct
#else
        where TWriteBuffer : struct, IWriteBuffer
        where TReadBuffer : struct, IReadBuffer
#endif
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

    // The Type-based CreateFormatter override below is reflection-based (MakeGenericType +
    // Activator.CreateInstance), which works for every buffer type on net481/netstandard2.1/net8.0.
    // On net9.0/net10.0, though, MessagePack's own buffer type (SerializerFoundation.
    // BufferWriterWriteBuffer) is a genuine ref struct, and reflection cannot construct a generic
    // type with a ref-struct type argument under any circumstances - this isn't an AOT-safety
    // nicety to skip, the reflection path is simply incapable of it (confirmed via a real
    // TypeLoadException from MakeGenericType). The generic CreateFormatter<TWriteBuffer,
    // TReadBuffer> override below exists specifically to give those two TFMs a non-reflective path.
#pragma warning disable MsgPack102, IL2071, IL3050
    public sealed class UUIDFormatterFactory : MessagePackFormatterFactory
    {
        public static readonly UUIDFormatterFactory Instance = new UUIDFormatterFactory();

#if NET9_0_OR_GREATER
        public override object? CreateFormatter<TWriteBuffer, TReadBuffer>(Type valueType)
        {
            if (valueType != typeof(UUID))
            {
                return null;
            }

            return new UUIDFormatter<TWriteBuffer, TReadBuffer>();
        }
#endif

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
