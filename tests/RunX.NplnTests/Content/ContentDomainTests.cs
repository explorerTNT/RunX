using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using FieldValue = Nn.Npln.Common.Value;
using Nn.Npln.Common;
using RunX.Npln.Adapters.Content;
using RunX.Npln.Domain.Content;
using static RunX.NplnTests.Content.ContentTestValues;

namespace RunX.NplnTests.Content;

/// <summary>Чистая логика записей игрока: размеры, сохранение, порядок значений, преобразования и запросы.</summary>
public sealed class ContentDomainTests
{
    [Fact]
    public void ValueSize_MatchesProtobufEncoding()
    {
        var map = Map(
            ("text", Text("привет")), ("int", Number(-5)), ("big", Number(1L << 40)), ("real", Real(1.5)),
            ("single", new FieldValue { FloatValue = 2.5f }), ("flag", Flag(true)), ("empty", new FieldValue { NullValue = NullValue.NullValue }),
            ("bytes", new FieldValue { BytesValue = ByteString.CopyFrom([1, 2, 3]) }),
            ("moment", new FieldValue { TimestampValue = Timestamp.FromDateTimeOffset(new DateTimeOffset(2026, 12, 23, 10, 20, 30, TimeSpan.Zero)) }),
            ("list", new FieldValue { ArrayValue = new ArrayValue { Values = { Number(1), Text("x") } } }),
            ("nested", new FieldValue { MapValue = Map(("a", Number(1))) }), ("ref", new FieldValue { ReferenceValue = "tenants/t/x" }));

        Assert.Equal(map.CalculateSize(), NplnValueSize.Of(NplnValueCodec.ReadMap(map)));
    }

    [Fact]
    public void ValueCodec_PreservesEveryTypeOnRoundTrip()
    {
        var map = Map(
            ("single", new FieldValue { FloatValue = 2.5f }), ("real", Real(2.5)), ("int", Number(-7)), ("bytes", new FieldValue { BytesValue = ByteString.CopyFrom([9, 8]) }),
            ("null", new FieldValue { NullValue = NullValue.NullValue }), ("ref", new FieldValue { ReferenceValue = "r" }));

        var round = NplnValueCodec.WriteMap(NplnValueCodec.ReadMap(map));

        Assert.Equal(map, round);
    }

    [Fact]
    public void SaveProgress_RaisesRankOnlyForwardAndClampsLevel()
    {
        var kept = NplnSaveProgress.Apply(
            NplnContentValues.Fields(("PlayerRank", NplnContentValues.Number(20)), ("WeaponLicense", NplnContentValues.Number(45)), ("Identifier", NplnContentValues.Text("1234"))),
            unlockPrivateBattle: true,
            starterLevel: 4,
            nameTag: "9999");

        Assert.Equal(20, kept.Get("PlayerRank")!.AsInteger());
        Assert.Equal(45, kept.Get("WeaponLicense")!.AsInteger());
        Assert.Equal("1234", kept.Get("Identifier")!.AsText());
        Assert.True(kept.Get("LobbyVersus")!.AsMap()!.Get("IsWatchedAfterFirstBattle")!.AsFlag());

        var raised = NplnSaveProgress.Apply(NplnContentValues.Fields(("Money", NplnContentValues.Number(1))), unlockPrivateBattle: false, starterLevel: 99, nameTag: "0007");

        // Уровень выше десяти ограничивается десятым: ранг 9, девять лицензий и открытые ранговые битвы.
        Assert.Equal(9, raised.Get("PlayerRank")!.AsInteger());
        Assert.Equal(0, raised.Get("PlayerRankExp")!.AsInteger());
        Assert.Equal(9, raised.Get("WeaponLicense")!.AsInteger());
        Assert.Equal("0007", raised.Get("Identifier")!.AsText());
        Assert.True(raised.Get("LobbyVersus")!.AsMap()!.Get("IsWatchedUnlockBankaraMatch")!.AsFlag());
        Assert.Null(raised.Get("LobbyVersus")!.AsMap()!.Get("IsWatchedAfterFirstBattle"));

        var untouched = NplnSaveProgress.Apply(NplnContentValues.Fields(("Money", NplnContentValues.Number(1))), unlockPrivateBattle: false, starterLevel: 1, nameTag: "0001");

        Assert.Null(untouched.Get("PlayerRank"));
        Assert.Null(untouched.Get("LobbyVersus"));
        Assert.Equal("0001", untouched.Get("Identifier")!.AsText());
    }

    [Fact]
    public void SaveMerge_MergesMapsAtEveryDepthAndStoresEmptyArrayAsNull()
    {
        var stored = NplnContentValues.Fields(
            ("a", NplnContentValues.Number(1)),
            ("deep", NplnContentValues.Fields(("x", NplnContentValues.Number(1)), ("inner", NplnContentValues.Fields(("keep", NplnContentValues.Flag(true)))))));

        var inner = new FieldValue { MapValue = Map(("add", Number(3))) };
        var deepPatch = new FieldValue { MapValue = Map(("y", Number(2)), ("inner", inner), ("gone", new FieldValue { ArrayValue = new ArrayValue() })) };
        var patch = Map(("a", Number(2)), ("deep", deepPatch));

        var merged = NplnSaveMerge.Merge(stored, NplnValueCodec.ReadMap(patch));

        Assert.Equal(2, merged.Get("a")!.AsInteger());
        var deep = merged.Get("deep")!.AsMap()!;
        Assert.Equal(1, deep.Get("x")!.AsInteger());
        Assert.Equal(2, deep.Get("y")!.AsInteger());
        var deeper = deep.Get("inner")!.AsMap()!;
        Assert.True(deeper.Get("keep")!.AsFlag());
        Assert.Equal(3, deeper.Get("add")!.AsInteger());
        Assert.True(deep.Get("gone") is NplnValue.Null);
        // Исходный словарь не изменён: его могут держать другие вызывающие.
        Assert.Equal(1, stored.Get("a")!.AsInteger());
        Assert.Null(stored.Get("deep")!.AsMap()!.Get("y"));
    }

    [Fact]
    public void ValueOrder_OrdersByTypeThenByValue()
    {
        NplnValue?[] ascending =
        [
            null, new NplnValue.Flag(false), new NplnValue.Flag(true), new NplnValue.Integer(-1), new NplnValue.Double(0.5), new NplnValue.Float(2.5f),
            new NplnValue.Moment(DateTimeOffset.UnixEpoch), new NplnValue.Text("a"), new NplnValue.Reference("z"), new NplnValue.Array([]), NplnContentValues.NoFields,
        ];

        for (var left = 0; left < ascending.Length; left++)
        {
            for (var right = 0; right < ascending.Length; right++)
            {
                Assert.Equal(Math.Sign(left - right), Math.Sign(NplnValueOrder.Compare(ascending[left], ascending[right])));
            }
        }

        Assert.Equal(0, NplnValueOrder.Compare(new NplnValue.Double(double.NaN), new NplnValue.Float(float.NaN)));
    }

    [Fact]
    public async Task DocumentCommit_TransformsKeepExtremesAndAddNumbers()
    {
        var store = new InMemoryDocumentStore(TimeProvider.System);
        var path = "users/u-me/x";
        var start = NplnContentValues.Fields(("hi", NplnContentValues.Number(10)), ("lo", NplnContentValues.Number(10)), ("d", NplnContentValues.Real(1)));
        await store.CommitAsync("u-me", [new NplnDocumentWrite.Update(path, start, [], null)], CancellationToken.None);

        var plan = await store.CommitAsync("u-me",
        [
            new NplnDocumentWrite.Transform(path,
            [
                new NplnFieldChange("hi", NplnFieldChange.Kind.Maximum, NplnContentValues.Number(3)),
                new NplnFieldChange("lo", NplnFieldChange.Kind.Minimum, NplnContentValues.Number(3)),
                new NplnFieldChange("d", NplnFieldChange.Kind.Increment, NplnContentValues.Real(0.5)),
                // К вещественному прибавляется целое: результат остаётся вещественным.
                new NplnFieldChange("d", NplnFieldChange.Kind.Increment, NplnContentValues.Number(1)),
            ]),
        ], CancellationToken.None);

        var results = Assert.Single(plan.Outcomes).TransformResults;
        Assert.Equal(10, results[0].AsInteger());
        Assert.Equal(3, results[1].AsInteger());
        Assert.Equal(1.5, ((NplnValue.Double)results[2]).Content);
        Assert.Equal(2.5, ((NplnValue.Double)results[3]).Content);
        var stored = await store.FindAsync(NplnDocumentArea.Player, path, CancellationToken.None);
        Assert.Equal(10, stored!.Fields.Get("hi")!.AsInteger());
        Assert.Equal(2.5, ((NplnValue.Double)stored.Fields.Get("d")!).Content);
    }

    [Fact]
    public async Task DocumentCommit_IsAtomicAcrossDocumentsAndAttachments()
    {
        var store = new InMemoryDocumentStore(TimeProvider.System);
        await store.CommitAsync("u-me",
        [
            new NplnDocumentWrite.Update("users/u-me/a", NplnContentValues.NoFields, [], null),
            new NplnDocumentWrite.PutAttachment("users/u-me/a", new byte[] { 1, 2 }, "image/png", null),
        ], CancellationToken.None);

        var failure = await Assert.ThrowsAsync<NplnContentException>(async () => await store.CommitAsync("u-me",
        [
            new NplnDocumentWrite.Update("users/u-me/b", NplnContentValues.NoFields, [], null),
            new NplnDocumentWrite.PutAttachment("users/u-other/c", new byte[] { 1 }, "image/png", null),
        ], CancellationToken.None));

        Assert.Equal(NplnContentException.Problem.PermissionDenied, failure.Reason);
        Assert.Equal(2, failure.OperationIndex);
        Assert.Equal("put-attachment", failure.OperationKind);
        Assert.Null(await store.FindAsync(NplnDocumentArea.Player, "users/u-me/b", CancellationToken.None));
        Assert.Equal(2, (await store.EntryAsync("users/u-me/a", CancellationToken.None)).AttachmentSize);
    }

    [Fact]
    public async Task QueryEngine_SelectsCollectionsUnderParentAndOrdersByName()
    {
        var store = new InMemoryDocumentStore(TimeProvider.System);
        foreach (var (path, value) in new[] { ("users/u/rewards/b", 2), ("users/u/rewards/a", 1), ("users/u/orders/order", 3), ("users/other/rewards/z", 9) })
        {
            await store.CommitAsync("u", [new NplnDocumentWrite.Update(path, NplnContentValues.Fields(("v", NplnContentValues.Number(value))), [], null)], CancellationToken.None);
        }

        var outcome = await store.QueryAsync(new NplnQuery
        {
            Parent = "users/u",
            From = [new NplnQuery.Collection("rewards", false)],
            OrderBy = [new NplnQuery.Ordering(NplnQuery.Name, false)],
        }, CancellationToken.None);

        Assert.Equal(["users/u/rewards/a", "users/u/rewards/b"], outcome.Documents.Select(document => document.Path).ToArray());
        Assert.Equal(0, outcome.Skipped);

        var afterCursor = await store.QueryAsync(new NplnQuery
        {
            Parent = "users/u",
            From = [new NplnQuery.Collection("rewards", false)],
            OrderBy = [new NplnQuery.Ordering(NplnQuery.Name, false)],
            StartAt = new NplnQuery.Cursor([new NplnValue.Reference("users/u/rewards/a")], false),
        }, CancellationToken.None);
        Assert.Equal("users/u/rewards/b", Assert.Single(afterCursor.Documents).Path);
    }

}
