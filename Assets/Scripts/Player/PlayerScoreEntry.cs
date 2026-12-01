using System;
using Unity.Netcode;

[Serializable]
public struct PlayerScoreEntry : INetworkSerializable, IEquatable<PlayerScoreEntry>
{
    public ulong clientId;
    public int score;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref clientId);
        serializer.SerializeValue(ref score);
    }

    public bool Equals(PlayerScoreEntry other)
    {
        return clientId == other.clientId && score == other.score;
    }
}