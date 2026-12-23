using System.Globalization;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Common;
using Nn.Npln.Toyohr.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Content;
using RunX.Npln.Ports.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Служба nn.npln.toyohr.v1.GameRecord: атрибуты игрока, испытания и измерения силы, сброс ранга
/// и теги отрядов. Записи лежат в тех же документах, что игра читает через ugcstore, поэтому после
/// NOT_FOUND чтения атрибутов InitializeAttributes создаёт документ, который следующее чтение найдёт.
/// </summary>
public sealed class GameRecordService(NplnTenant tenant, INplnDocumentStore store, GameRecordTags tags, ILogger<GameRecordService> logger) : GameRecord.GameRecordBase
{
    public override Task<BankaraChallenge> CreateBankaraChallenge(CreateBankaraChallengeRequest request, ServerCallContext context)
    {
        var user = NplnCalls.RequireUser(context).UserName!;
        return NplnContentErrors.AnswerAsync(async () =>
        {
            var sent = request.BankaraChallenge;
            var id = Identifier(sent?.Name);
            var path = NplnContentPaths.BankaraChallenge(user, id);
            var fields = Overlay(NplnMeasurementDefaults.BankaraChallenge(), sent?.Fields);
            var record = await PutAsync(path, (current, now) => new NplnStoredDocument(path, fields, current?.Created ?? now, now), context.CancellationToken).ConfigureAwait(false);
            logger.LogInformation("GameRecord CreateBankaraChallenge: запись создана");
            return new BankaraChallenge
            {
                Name = NplnContentNames.BankaraChallenge(tenant.ResourceName, user, id),
                Fields = NplnValueCodec.WriteMap(record.Fields),
                CreateTime = NplnDocumentCodec.Stamp(record.Created),
                UpdateTime = NplnDocumentCodec.Stamp(record.Updated),
                Document = Document(record.Path),
            };
        });
    }

    /// <summary>
    /// Вызывается после NOT_FOUND чтения атрибутов. Ответ UNIMPLEMENTED даёт игре ошибку 2321-4224,
    /// поэтому инициализация всегда отвечает: игра разбирает только словарь attributes.
    /// </summary>
    public override Task<InitializeAttributesResponse> InitializeAttributes(InitializeAttributesRequest request, ServerCallContext context)
    {
        var user = NplnCalls.RequireUser(context).UserName!;
        return NplnContentErrors.AnswerAsync(async () =>
        {
            var reassign = new HashSet<string>(StringComparer.Ordinal);
            var coop = request.InitialCoop is not null || request.CoopShift is not null || request.CoopGrade is not null;
            var path = coop ? NplnContentPaths.CoopAttribute(user) : NplnContentPaths.VersusAttribute(user);
            var defaults = coop
                ? NplnRecordAttributes.Coop(new NplnRecordAttributes.CoopSeed(request.CoopShift?.ShiftId, request.CoopGrade?.TotalGradePoint), reassign)
                : NplnRecordAttributes.Versus(ReadVersusSeed(request), reassign);
            var record = await PutAsync(path, (current, now) =>
            {
                // Повторная инициализация дополняет запись и не стирает прогресс.
                var (fields, changed) = NplnRecordAttributes.Fill(current?.Fields, defaults, reassign);
                return changed ? new NplnStoredDocument(path, fields, current?.Created ?? now, now) : null;
            }, context.CancellationToken).ConfigureAwait(false);
            logger.LogInformation("GameRecord InitializeAttributes: {Mode}", coop ? "coop" : "versus");
            return new InitializeAttributesResponse { Attributes = NplnValueCodec.WriteMap(record.Fields), Document = Document(path) };
        });
    }

    public override Task<FestPowerMeasurement> CreateFestPowerMeasurement(CreateFestPowerMeasurementRequest request, ServerCallContext context)
    {
        var user = NplnCalls.RequireUser(context).UserName!;
        return NplnContentErrors.AnswerAsync(async () =>
        {
            var sent = request.FestPowerMeasurement;
            var id = Identifier(sent?.Name);
            var path = NplnContentPaths.FestPowerMeasurement(user, id);
            var fields = Overlay(NplnMeasurementDefaults.FestPower(), sent?.Fields);
            var record = await PutAsync(path, (current, now) => new NplnStoredDocument(path, fields, current?.Created ?? now, now), context.CancellationToken).ConfigureAwait(false);
            return new FestPowerMeasurement
            {
                Name = NplnContentNames.FestPowerMeasurement(tenant.ResourceName, user, id),
                Fields = NplnValueCodec.WriteMap(record.Fields),
                CreateTime = NplnDocumentCodec.Stamp(record.Created),
                UpdateTime = NplnDocumentCodec.Stamp(record.Updated),
                Document = Document(record.Path),
            };
        });
    }

    public override Task<InitializeTagResponse> InitializeTag(InitializeTagRequest request, ServerCallContext context) =>
        NplnContentErrors.AnswerAsync(() => tags.InitializeAsync(request, NplnCalls.RequireUser(context).UserName!, context.CancellationToken));

    public override Task<PrepareTagResponse> PrepareTag(PrepareTagRequest request, ServerCallContext context) =>
        NplnContentErrors.AnswerAsync(() => tags.PrepareAsync(request, NplnCalls.RequireUser(context).UserName!, context.CancellationToken));

    public override Task<GetTagResponse> GetTag(GetTagRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return NplnContentErrors.AnswerAsync(() => tags.GetAsync(request, context.CancellationToken));
    }

    public override Task<SelectTagsResponse> SelectTags(SelectTagsRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return Task.FromResult(GameRecordTags.Select());
    }

    public override Task<PrepareBankaraPowerMeasurementResponse> PrepareBankaraPowerMeasurement(PrepareBankaraPowerMeasurementRequest request, ServerCallContext context)
    {
        var user = NplnCalls.RequireUser(context).UserName!;
        return NplnContentErrors.AnswerAsync(async () =>
        {
            // Измерение одно на тег и правило: повторная подготовка возвращает существующее.
            var id = MeasurementId(request.Tag, user) + "_" + Rule(request.Rule);
            var record = await MeasureAsync(NplnContentPaths.BankaraPowerMeasurement(user, id), NplnMeasurementDefaults.BankaraPower(), context.CancellationToken).ConfigureAwait(false);
            return new PrepareBankaraPowerMeasurementResponse
            {
                Measurement = new BankaraPowerMeasurement
                {
                    Name = NplnContentNames.BankaraPowerMeasurement(tenant.ResourceName, user, id),
                    Fields = NplnValueCodec.WriteMap(record.Fields),
                    CreateTime = NplnDocumentCodec.Stamp(record.Created),
                    UpdateTime = NplnDocumentCodec.Stamp(record.Updated),
                    Document = Document(record.Path),
                },
            };
        });
    }

    public override Task<PrepareLeaguePowerMeasurementResponse> PrepareLeaguePowerMeasurement(PrepareLeaguePowerMeasurementRequest request, ServerCallContext context)
    {
        var user = NplnCalls.RequireUser(context).UserName!;
        return NplnContentErrors.AnswerAsync(async () =>
        {
            var id = MeasurementId(request.Tag, user) + "_" + Rule(request.Rule);
            var schedule = NplnContentNames.LastSegment(request.LeagueSchedule);
            if (schedule.Length > 0)
            {
                id = NplnContentNames.RequireSegment(schedule) + "_" + id;
            }

            var record = await MeasureAsync(NplnContentPaths.LeaguePowerMeasurement(user, id), NplnMeasurementDefaults.LeaguePower(), context.CancellationToken).ConfigureAwait(false);
            return new PrepareLeaguePowerMeasurementResponse
            {
                Measurement = new LeaguePowerMeasurement
                {
                    Name = NplnContentNames.LeaguePowerMeasurement(tenant.ResourceName, user, id),
                    Fields = NplnValueCodec.WriteMap(record.Fields),
                    CreateTime = NplnDocumentCodec.Stamp(record.Created),
                    UpdateTime = NplnDocumentCodec.Stamp(record.Updated),
                    Document = Document(record.Path),
                },
            };
        });
    }

    public override Task<ResetUdemaeResponse> ResetUdemae(ResetUdemaeRequest request, ServerCallContext context)
    {
        var user = NplnCalls.RequireUser(context).UserName!;
        return NplnContentErrors.AnswerAsync(async () =>
        {
            // Ранг сбрасывается только у вызывающего: поле user запроса не даёт права трогать чужой.
            var season = request.SeasonId > 0 ? request.SeasonId : NplnRecordAttributes.DefaultSeason;
            var path = NplnContentPaths.VersusAttribute(user);
            long rank = 0;
            var record = await PutAsync(path, (current, now) =>
            {
                var (fields, newRank) = NplnRecordAttributes.ResetRank(current?.Fields ?? NplnContentValues.NoFields, season);
                rank = newRank;
                return new NplnStoredDocument(path, fields, current?.Created ?? now, now);
            }, context.CancellationToken).ConfigureAwait(false);
            logger.LogInformation("GameRecord ResetUdemae: ранг {Rank}", rank);
            return new ResetUdemaeResponse { Udemae = (int)rank, Attributes = NplnValueCodec.WriteMap(record.Fields), Document = Document(path) };
        });
    }

    public override Task<PrepareWeaponPowerMeasurementResponse> PrepareWeaponPowerMeasurement(PrepareWeaponPowerMeasurementRequest request, ServerCallContext context)
    {
        var user = NplnCalls.RequireUser(context).UserName!;
        return NplnContentErrors.AnswerAsync(async () =>
        {
            var weaponId = request.WeaponId;
            var record = await MeasureAsync(NplnContentPaths.WeaponPowerMeasurement(user, weaponId), NplnMeasurementDefaults.WeaponPower(weaponId), context.CancellationToken).ConfigureAwait(false);
            return new PrepareWeaponPowerMeasurementResponse
            {
                Measurement = new WeaponPowerMeasurement
                {
                    Name = NplnContentNames.WeaponPowerMeasurement(tenant.ResourceName, user, weaponId),
                    Fields = NplnValueCodec.WriteMap(record.Fields),
                    CreateTime = NplnDocumentCodec.Stamp(record.Created),
                    UpdateTime = NplnDocumentCodec.Stamp(record.Updated),
                    Document = Document(record.Path),
                },
            };
        });
    }

    private static NplnRecordAttributes.VersusSeed ReadVersusSeed(InitializeAttributesRequest request) => new(
        request.InitialVs is { SeasonId: > 0 } ? request.InitialVs.SeasonId
            : request.NewSeason is { SeasonId: > 0 } ? request.NewSeason.SeasonId
            : NplnRecordAttributes.DefaultSeason,
        request.InitialVs is null ? null : ValidateRate(request.InitialVs.InitialRate),
        Rules(request.Area is not null, request.Lift is not null, request.Goal is not null, request.Clam is not null),
        Rules(request.XPowerArea is not null, request.XPowerLift is not null, request.XPowerGoal is not null, request.XPowerClam is not null));

    /// <summary>Правила, для которых запрос инициализирует рейтинг: область, башня, рыба и моллюск, в порядке суффиксов.</summary>
    private static IReadOnlyList<string> Rules(params bool[] present)
    {
        var suffixes = new[] { "ar", "lf", "gl", "cl" };
        var rules = new List<string>();
        for (var index = 0; index < present.Length; index++)
        {
            if (present[index])
            {
                rules.Add(suffixes[index]);
            }
        }

        return rules;
    }

    private static double? ValidateRate(double rate) =>
        double.IsNaN(rate) || double.IsInfinity(rate) || Math.Abs(rate) > float.MaxValue
            ? throw NplnContentException.InvalidArgument("invalid initial rate")
            : rate;

    private async Task<NplnStoredDocument> MeasureAsync(string path, NplnValue.Map defaults, CancellationToken cancellationToken) =>
        await PutAsync(path, (current, now) => current is null ? new NplnStoredDocument(path, defaults, now, now) : null, cancellationToken).ConfigureAwait(false);

    private async Task<NplnStoredDocument> PutAsync(string path, Func<NplnStoredDocument?, DateTimeOffset, NplnStoredDocument?> compose, CancellationToken cancellationToken) =>
        await store.ModifyAsync(NplnDocumentArea.Player, path, compose, cancellationToken).ConfigureAwait(false)
        ?? throw new InvalidOperationException("record was not stored");

    private string Document(string path) => NplnContentNames.Document(tenant.ResourceName, path);

    private static string MeasurementId(string? tag, string user) => NplnContentNames.LastSegment(tag) is { Length: > 0 } named ? NplnContentNames.RequireSegment(named) : user;

    private static string Rule(int rule) => rule.ToString(CultureInfo.InvariantCulture);

    /// <summary>Идентификатор записи: предложенный игрой последний сегмент имени или новый, если предложенный непригоден.</summary>
    private static string Identifier(string? proposed)
    {
        var id = NplnContentNames.LastSegment(proposed);
        return id.Length is > 0 and <= 128 && id.All(symbol => char.IsAsciiLetterOrDigit(symbol) || symbol is '-' or '_' or '.') ? id : Guid.NewGuid().ToString();
    }

    private static NplnValue.Map Overlay(NplnValue.Map defaults, MapValue? sent)
    {
        var fields = defaults;
        if (sent is not null)
        {
            foreach (var (key, value) in sent.Fields)
            {
                fields = fields.With(key, NplnValueCodec.Read(value));
            }
        }

        return fields;
    }
}
