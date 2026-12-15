using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Pages.Admin.Sessions;

/// <summary>Список активных и отозванных сессий с отзывом.</summary>
public sealed class IndexModel(ISessionCommands sessions, IAccountQueries accounts) : SessionListPageModel(sessions, accounts)
{
    /// <inheritdoc />
    protected override SessionKind Kind => SessionKind.Session;

    /// <inheritdoc />
    protected override string PageName => "Index";

    /// <inheritdoc />
    protected override string SuccessMessage => "Сессия отозвана.";
}
