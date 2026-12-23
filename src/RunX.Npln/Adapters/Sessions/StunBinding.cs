using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// STUN Binding по RFC 5389 и RFC 8489 в том объёме, который нужен игре. Игра шлёт каждому
/// серверу из списка 20-байтовый Binding Request раз в секунду с одного UDP-сокета и принимает
/// любой ответ от 20 байт от того же адреса и порта, в котором повторён её идентификатор транзакции.
/// Отвеччик повторяет идентификатор и добавляет XOR-MAPPED-ADDRESS: так ответ годится и для
/// настоящих клиентов STUN.
/// </summary>
public static class StunBinding
{
    public const int HeaderSize = 20;

    private const ushort BindingRequest = 0x0001;

    private const ushort BindingSuccess = 0x0101;

    private const ushort XorMappedAddress = 0x0020;

    private const uint MagicCookie = 0x2112A442;

    /// <summary>Это Binding Request с волшебным словом, то есть запрос по стандарту, а не случайный пакет.</summary>
    public static bool IsBindingRequest(ReadOnlySpan<byte> datagram) =>
        datagram.Length >= HeaderSize
        && BinaryPrimitives.ReadUInt16BigEndian(datagram[..2]) == BindingRequest
        && BinaryPrimitives.ReadUInt32BigEndian(datagram[4..8]) == MagicCookie;

    /// <summary>Успешный ответ на запрос с адресом отвечившего сокета.</summary>
    public static byte[] SuccessResponse(ReadOnlySpan<byte> request, IPEndPoint peer)
    {
        var mappedSize = peer.Address.AddressFamily == AddressFamily.InterNetworkV6 ? 20 : 8;
        var response = new byte[HeaderSize + 4 + mappedSize];
        BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(0, 2), BindingSuccess);
        BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(2, 2), (ushort)(4 + mappedSize));
        BinaryPrimitives.WriteUInt32BigEndian(response.AsSpan(4, 4), MagicCookie);
        request[8..HeaderSize].CopyTo(response.AsSpan(8, 12));

        var attribute = response.AsSpan(HeaderSize);
        BinaryPrimitives.WriteUInt16BigEndian(attribute[..2], XorMappedAddress);
        BinaryPrimitives.WriteUInt16BigEndian(attribute[2..4], (ushort)mappedSize);
        attribute[4] = peer.Address.AddressFamily == AddressFamily.InterNetworkV6 ? (byte)0x02 : (byte)0x01;
        BinaryPrimitives.WriteUInt16BigEndian(attribute[6..8], (ushort)(peer.Port ^ (MagicCookie >> 16)));

        // Адрес кодируется XOR с волшебным словом, а для IPv6 ещё и с идентификатором транзакции.
        var address = peer.Address.GetAddressBytes();
        var masked = new byte[address.Length == 4 ? 4 : 16];
        if (address.Length == 4)
        {
            BinaryPrimitives.WriteUInt32BigEndian(masked, BinaryPrimitives.ReadUInt32BigEndian(address) ^ MagicCookie);
        }
        else
        {
            for (var index = 0; index < 16; index++)
            {
                masked[index] = (byte)(address[index] ^ request[4 + index]);
            }
        }

        masked.CopyTo(attribute[8..]);
        return response;
    }
}
