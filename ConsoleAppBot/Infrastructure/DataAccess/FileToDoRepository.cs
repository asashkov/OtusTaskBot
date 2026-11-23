using OtusTaskBot.Core.DataAccess;
using OtusTaskBot.Core.Entities;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace OtusTaskBot.Infrastructure.DataAccess;

internal class FileToDoRepository(string baseDir, string indexFilePath) : IToDoRepository
{
    private readonly string? _baseDir = baseDir;
    private readonly string? _indexFilePath = indexFilePath;

    private readonly string? _indexFilePath = null;

    private const string FileExtension = ".json";

    private readonly JsonSerializerOptions _options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

        _indexFilePath = Path.Combine(_baseDir, IndexFile);

        if (!File.Exists(_indexFilePath))
            File.Create(_indexFilePath);
    }

    public async Task<IReadOnlyList<ToDoItem>> GetAllByUserId(Guid userId, CancellationToken ct)
    {
        List<ToDoItem> toDoItems = [];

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

            Dictionary<Guid, List<Guid>> indexData = string.IsNullOrWhiteSpace(indexText)
                ? []
                : JsonSerializer.Deserialize<Dictionary<Guid, List<Guid>>>(indexText, _options)
                ?? [];

            if (indexData.Count == 0)
                return toDoItems;

            foreach (var (key, values) in indexData)
            {
                if (key.Equals(userId))
                {
                    
                foreach (var value in values)
                {
                        await using var fileStream = new FileStream(
                            Path.Combine(_baseDir!, key.ToString(), $"{value}{FileExtension}"),
                            FileMode.Open,
                            FileAccess.Read,
                            FileShare.Read
                        );

                        ToDoItem? toDoItem = await JsonSerializer.DeserializeAsync<ToDoItem>(fileStream, _options, ct);

                    toDoItems.Add(toDoItem!);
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

        return toDoItems;
    }

    public async Task<IReadOnlyList<ToDoItem>> GetActiveByUserId(Guid userId, CancellationToken ct)
    {
        var userTasks = await GetAllByUserId(userId, ct);
        return userTasks.Where(item => item.State.Equals(ToDoItemState.Active)).ToList();
    }

    public async Task<IReadOnlyList<ToDoItem>> GetCompletedByUserId(Guid userId, CancellationToken ct)
    {
        var userTasks = await GetAllByUserId(userId, ct);
        return userTasks.Where(item => item.State.Equals(ToDoItemState.Completed)).ToList();
    }

    public async Task<ToDoItem?> Get(Guid id, CancellationToken ct)
    {
        ToDoItem? toDoItem = null;

        try
        {
            await using var fs = new FileStream(
                _indexFilePath!,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                4096,
                true
            );

            using var sr = new StreamReader(fs);
            var indexText = await sr.ReadToEndAsync(cancellationToken: ct);

            Dictionary<Guid, List<Guid>> indexData = string.IsNullOrWhiteSpace(indexText)
                ? []
                : JsonSerializer.Deserialize<Dictionary<Guid, List<Guid>>>(indexText, _options)
                ?? [];

            if (indexData.Count == 0)
                return null;

            foreach (var (key, values) in indexData)
                    {
                if (values.Contains(id))
                        {
                    await using var fileStream = new FileStream(
                        Path.Combine(_baseDir!, key.ToString(), $"{id}{FileExtension}"),
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.Read
                    );

                    using var fsr = new StreamReader(fileStream);
                    return await JsonSerializer.DeserializeAsync<ToDoItem>(fsr.BaseStream, _options, ct);
                            }
                        }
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

    public async Task Add(ToDoItem item, CancellationToken ct)
    {
        await CreateOrUpdateToDoItemFile(item, ct);
        await UpdateIndexFile(item.User.UserId, item.Id, FileOperationType.ADDITION, ct);
    }

    public async Task Update(ToDoItem item, CancellationToken ct)
    {
        await CreateOrUpdateToDoItemFile(item, ct);
    }

    public async Task Delete(Guid id, CancellationToken ct)
    {
        var toDoItem = await Get(id, ct);
        var userId = toDoItem!.User.UserId;

        try
        {
        await Task.Run(() =>
        {
                var filePath = Path.Combine(_baseDir!, userId.ToString(), $"{id}{FileExtension}");

            if (!File.Exists(filePath))
                return;

            File.Delete(filePath);
        }, ct);

        var toDoItem = await Get(id, ct);
        var userId = toDoItem!.User.UserId.ToString();

        var index = File.ReadAllText(_indexFilePath!);

        Dictionary<string, List<string>> indexData = string.IsNullOrWhiteSpace(index)
            ? []
            : JsonSerializer.Deserialize<Dictionary<string, List<string>>>(index)
            ?? [];

        if (!indexData.TryGetValue(userId, out List<string>? values))
        {
            values = [];
        }
        catch (FileNotFoundException e)
        {
            Console.WriteLine(e.Message);
        }

        await UpdateIndexFile(userId, id, FileOperationType.DELETION, ct);
    }

    public async Task<bool> ExistsByName(Guid userId, string name, CancellationToken ct)
    {
        var userTasks = await Find(userId, toDoItem => toDoItem.Name.Equals(name), ct);

        return userTasks.Count != 0;
    }

    public async Task<int> CountActive(Guid userId, CancellationToken ct)
    {
        return (await GetActiveByUserId(userId, ct)).Count;
    }

    public async Task<IReadOnlyList<ToDoItem>> Find(Guid userId, Func<ToDoItem, bool> predicate, CancellationToken ct)
    {
        return (await GetAllByUserId(userId, ct)).Where(predicate).ToList();
    }

    private async Task CreateOrUpdateToDoItemFile(ToDoItem item, CancellationToken ct)
    {
        var itemFolder = Path.Combine(_baseDir!, item.User.UserId.ToString());

        if (!Directory.Exists(itemFolder))
            Directory.CreateDirectory(itemFolder);

        try
        {
            await using var fs = new FileStream(
                Path.Combine(itemFolder, $"{item.Id}{FileExtension}"),
                FileMode.Create,
                FileAccess.Write,
                FileShare.Read,
                4096,
                true
            );

            await using var sw = new StreamWriter(fs);
            await JsonSerializer.SerializeAsync(sw.BaseStream, item, _options, ct);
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

    private async Task UpdateIndexFile(Guid userId, Guid itemId, FileOperationType operationType, CancellationToken ct)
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
            var text = await sr.ReadToEndAsync(cancellationToken: ct);

            Dictionary<Guid, List<Guid>> indexFileData = string.IsNullOrWhiteSpace(text)
            ? []
                : JsonSerializer.Deserialize<Dictionary<Guid, List<Guid>>>(text, _options)
            ?? [];

            if (!indexFileData.TryGetValue(userId, out List<Guid>? values))
                values = [];

            switch (operationType)
        {
                case FileOperationType.ADDITION:
                    if (values!.Contains(itemId))
                        return;

                    values.Add(itemId);
                    break;
                case FileOperationType.DELETION:
                    if (!values!.Contains(itemId))
                        return;

                    values.Remove(itemId);
                    break;
        }

            indexFileData[userId] = values!;

            // Return cursor position to the start of file and delete previous text
            fs.Position = 0;
            fs.SetLength(0);

            await using var sw = new StreamWriter(fs);
            await JsonSerializer.SerializeAsync(sw.BaseStream, indexFileData, _options, ct);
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
