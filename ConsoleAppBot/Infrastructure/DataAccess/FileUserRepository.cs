using OtusTaskBot.Core.DataAccess;
using OtusTaskBot.Core.Entities;
using System.Text.Json;

namespace OtusTaskBot.Infrastructure.DataAccess;

internal class FileUserRepository(string baseDir, string indexFilePath) : IUserRepository
{
    private readonly string? _baseDir = baseDir;
    private readonly string? _indexFilePath = indexFilePath;

    private readonly string? _baseDir = null;

    private readonly string? _indexFilePath = null;

    private const string FileExtension = ".json";

    private readonly JsonSerializerOptions _options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

        _indexFilePath = Path.Combine(_baseDir, IndexFile);

        if (!File.Exists(_indexFilePath))
            File.Create(_indexFilePath);
    }

    public async Task<ToDoUser?> GetUser(Guid userId, CancellationToken ct)
    {
        ToDoUser? toDoUser = null;

        try
        {
            await using var index = new FileStream(
                _indexFilePath!,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                4096,
                true
            );

            using var indexReader = new StreamReader(index);
            var indexText = await indexReader.ReadToEndAsync(cancellationToken: ct);

            Dictionary<Guid, string> indexData = string.IsNullOrWhiteSpace(indexText)
                ? []
                : JsonSerializer.Deserialize<Dictionary<Guid, string>>(indexText, _options)
                ?? [];

            if (indexData.Count == 0)
                return null;

                foreach (var key in indexData.Keys)
                {
                if (key.Equals(userId))
                    {
                    await using var fileStream = new FileStream(
                        Path.Combine(_baseDir!, $"{key}{FileExtension}"),
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.Read
                    );

                    return await JsonSerializer.DeserializeAsync<ToDoUser>(fileStream, _options, ct);
                    }
                }
            }
        }
        catch (FileNotFoundException e)
        {
            Console.WriteLine(e.Message);
        }
        catch (JsonException e)
        {
            Console.WriteLine(e.Message);
        }

        return null;
    }

    public async Task<ToDoUser?> GetUserByTelegramUserId(long telegramUserId, CancellationToken ct)
    {
        ToDoUser? toDoUser = null;

        try
        {
            await using var index = new FileStream(
                _indexFilePath!,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                4096,
                true
            );

            using var indexReader = new StreamReader(index);
            var indexText = await indexReader.ReadToEndAsync(cancellationToken: ct);

            Dictionary<Guid, long> indexData = string.IsNullOrWhiteSpace(indexText)
                ? []
                : JsonSerializer.Deserialize<Dictionary<Guid, long>>(indexText, _options)
                ?? [];

            if (indexData.Count == 0)
                return null;
            
            foreach (var (key, value) in indexData)
                    {
                if (value!.Equals(telegramUserId))
                        {
                    await using var fileStream = new FileStream(
                        Path.Combine(_baseDir!, $"{key}{FileExtension}"),
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.Read
                    );

                    return await JsonSerializer.DeserializeAsync<ToDoUser>(fileStream, _options, ct);
                }
            }
        }
        catch (FileNotFoundException e)
        {
            Console.WriteLine(e.Message);
        }
        catch (JsonException e)
        {
            Console.WriteLine(e.Message);
        }

        return null;
    }

    public async Task Add(ToDoUser user, CancellationToken ct)
    {
        try
        {
            await using var fileStream = new FileStream(
                Path.Combine(_baseDir!, $"{user.UserId}{FileExtension}"),
                FileMode.OpenOrCreate,
                FileAccess.Write,
                FileShare.Read,
                4096,
                true
            );

            await using var taskWriter = new StreamWriter(fileStream);
        await JsonSerializer.SerializeAsync(taskWriter.BaseStream, user, _options, ct);
        }
        catch (FileNotFoundException e)
        {
            Console.WriteLine(e.Message);
        }
        catch (JsonException e)
        {
            Console.WriteLine(e.Message);
        }

        await UpdateIndexFile(user, ct);
    }

    private async Task UpdateIndexFile(ToDoUser user, CancellationToken ct)
    {
        try
        {
            await using var fs = new FileStream(
                _indexFilePath!,
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.Read,
                4096,
                true
            );

            using var sr = new StreamReader(fs);
            var indexFileText = await sr.ReadToEndAsync(cancellationToken: ct);

            Dictionary<Guid, long> indexData = string.IsNullOrWhiteSpace(indexFileText)
            ? []
                : JsonSerializer.Deserialize<Dictionary<Guid, long>>(indexFileText, _options)
            ?? [];

            if (indexData.TryGetValue(user.UserId, out long value))
        {
                return;
        }

            indexData.Add(user.UserId, user.TelegramUserId);

            // Return cursor position to the start of file and delete previous text
            fs.Position = 0;
            fs.SetLength(0);

            await using var sw = new StreamWriter(fs);
            await JsonSerializer.SerializeAsync(sw.BaseStream, indexData, _options, ct);
        }
        catch (FileNotFoundException e)
        {
            Console.WriteLine(e.Message);
        }
        catch (JsonException e)
        {
            Console.WriteLine(e.Message);
        }
    }
}
