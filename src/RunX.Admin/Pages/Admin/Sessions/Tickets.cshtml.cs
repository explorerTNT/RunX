using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Pages.Admin.Sessions;

/// <summary>Список выданных билетов с отзывом.</summary>
public sealed class TicketsModel(ISessionCommands sessions, IAccountQueries accounts) : SessionListPageModel(sessions, accounts)
{
    /// <inheritdoc />
    protected override SessionKind Kind => SessionKind.Ticket;

    /// <inheritdoc />
    protected override string PageName => "Tickets";

    /// <inheritdoc />
    protected override string SuccessMessage => "Билет отозван.";
}
