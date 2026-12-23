using RunX.Npln.Domain;

namespace RunX.Npln.Ports;

/// <summary>Известные серверу игроки тенанта: соответствие имени, внешнего идентификатора и короткого идентификатора.</summary>
public interface INplnUserRegistry
{
    /// <summary>Запоминает игрока, вошедшего в тенант.</summary>
    void Remember(NplnPlayer player);

    NplnPlayer? FindByUserName(string userName);

    NplnPlayer? FindByExternalId(string externalId);

    /// <summary>Ищет по короткому идентификатору. null, если такой игрок не входил.</summary>
    NplnPlayer? FindByShortId(long shortId);

    /// <summary>Короткий идентификатор по имени пользователя. Для неизвестного игрока выводится из имени.</summary>
    long ShortId(string userName);
}
