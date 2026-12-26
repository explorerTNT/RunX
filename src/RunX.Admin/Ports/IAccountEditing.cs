namespace RunX.Admin.Ports;

/// <summary>
/// Может ли панель менять аккаунты. Зависит от хранилища: временное хранилище панели записывает,
/// адаптер над Identity пока только читает. Страницы скрывают формы действий, когда записи нет.
/// </summary>
public interface IAccountEditing
{
    /// <summary>Сообщение отказа для интерфейса, когда запись недоступна.</summary>
    const string ReadOnlyMessage =
        "Панель пока только читает аккаунты из хранилища Identity: блокировка и смена роли не выполняются.";

    /// <summary>Доступна ли запись.</summary>
    bool CanEdit { get; }
}
