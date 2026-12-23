using Nn.Npln.Messaging.V1;

namespace RunX.Npln.Adapters;

/// <summary>Одна позиция в очереди игрока: сообщение (отправитель) или подтверждение (подтвердивший).</summary>
internal readonly record struct QueuedMessage(long Sequence, DateTimeOffset QueuedAt, string From, RecvMessage? Message, RecvAck? Ack);
