using RunX.Admin.Ports;

namespace RunX.Admin.Adapters;

/// <summary>
/// Доступность записи аккаунтов для страниц: одно из двух готовых значений, <see cref="Enabled"/>
/// для временного хранилища панели и <see cref="Disabled"/>, когда панель читает Identity.
/// </summary>
/// <param name="canEdit">Доступна ли запись.</param>
public sealed class AccountEditing(bool canEdit) : IAccountEditing
{
    /// <summary>Запись доступна: временное хранилище панели.</summary>
    public static IAccountEditing Enabled { get; } = new AccountEditing(true);

    /// <summary>Запись недоступна: панель только читает хранилище Identity.</summary>
    public static IAccountEditing Disabled { get; } = new AccountEditing(false);

    /// <inheritdoc />
    public bool CanEdit { get; } = canEdit;
}
