using System.Text.Json;
using RunX.ConsoleServices.Domain;

namespace RunX.UnitTests;

/// <summary>
/// Ответы dragons: фиксированные состояния и пустые списки, имена полей как в протоколе.
/// </summary>
public sealed class ConsoleServicesDragonsResponsesTests
{
    [Fact]
    public void MigrationState_SerializesToCompletedAndNone()
    {
        Assert.Equal("{\"state\":\"COMPLETED\",\"migration_state\":\"NONE\"}", JsonSerializer.Serialize(DragonsResponses.MigrationState(), ConsoleJson.Options));
    }

    [Fact]
    public void EmptyElicenseArchives_SerializesToEmptyList()
    {
        Assert.Equal("{\"elicense_archives\":[]}", JsonSerializer.Serialize(DragonsResponses.EmptyElicenseArchives(), ConsoleJson.Options));
    }

    [Fact]
    public void EmptyElicenses_SerializesToEmptyList()
    {
        Assert.Equal("{\"elicenses\":[]}", JsonSerializer.Serialize(DragonsResponses.EmptyElicenses(), ConsoleJson.Options));
    }
}
