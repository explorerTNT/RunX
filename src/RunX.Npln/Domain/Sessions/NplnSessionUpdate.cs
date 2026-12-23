namespace RunX.Npln.Domain.Sessions;

/// <summary>Результат операции над состоянием и события, которые она породила.</summary>
public sealed record NplnSessionUpdate<TResult>(TResult Value, IReadOnlyList<NplnSessionEvent> Events);
