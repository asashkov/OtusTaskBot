using OtusTaskBot.Core.DataAccess;
using OtusTaskBot.Core.Entities;
using System.Text.Json;

namespace OtusTaskBot.Infrastructure.DataAccess;

public class FileToDoListRepository(string baseDir, string indexFilePath) : IToDoListRepository
{
    private readonly string? _baseDir = baseDir;
    private readonly string? _indexFilePath = indexFilePath;

    private const string FileExtension = ".json";

    private readonly JsonSerializerOptions _options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public async Task<ToDoList?> Get(Guid id, CancellationToken ct)
    {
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

            using var indexReader = new StreamReader(fs);
            var indexText = await indexReader.ReadToEndAsync(cancellationToken: ct);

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
                    return await JsonSerializer.DeserializeAsync<ToDoList>(fsr.BaseStream, _options, ct);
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
    
    public async Task<IReadOnlyList<ToDoList>> GetByUserId(Guid userId, CancellationToken ct)
    {
        List<ToDoList> toDoListItems = [];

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
                return toDoListItems;

            if (indexData.TryGetValue(userId, out List<Guid> values))
            {
                foreach (var value in values)
                {
                    await using var fileStream = new FileStream(
                        Path.Combine(_baseDir!, userId.ToString(), $"{value}{FileExtension}"),
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.Read
                    );

                    ToDoList? toDoList = await JsonSerializer.DeserializeAsync<ToDoList>(fileStream, _options, ct);
                    toDoListItems.Add(toDoList!);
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

        return toDoListItems;
    }

    public async Task Add(ToDoList list, CancellationToken ct)
    {
        var itemFolder = Path.Combine(_baseDir!, list.User.UserId.ToString());

        if (!Directory.Exists(itemFolder))
            Directory.CreateDirectory(itemFolder);

        try
        {
            await using var fs = new FileStream(
                Path.Combine(itemFolder, $"{list.Id}{FileExtension}"),
                FileMode.Create,
                FileAccess.Write,
                FileShare.Read,
                4096,
                true
            );

            await using var sw = new StreamWriter(fs);
            await JsonSerializer.SerializeAsync(sw.BaseStream, list, _options, ct);
        }
        catch (FileNotFoundException e)
        {
            Console.WriteLine(e.Message);
        }
        catch (JsonException e)
        {
            Console.WriteLine(e.Message);
        }

        await UpdateIndexFile(list.User.UserId, list.Id, FileOperationType.ADDITION, ct);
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
        }
        catch (FileNotFoundException e)
        {
            Console.WriteLine(e.Message);
        }

        await UpdateIndexFile(userId, id, FileOperationType.DELETION, ct);
    }

    public async Task<bool> ExistsByName(Guid userId, string name, CancellationToken ct)
    {
        return (await GetByUserId(userId, ct)).Any(toDoItem => toDoItem.Name.Equals(name));
    }

    private async Task UpdateIndexFile(Guid userId, Guid listId, FileOperationType operationType, CancellationToken ct)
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
                    if (values!.Contains(listId))
                        return;

                    values.Add(listId);
                    break;
                case FileOperationType.DELETION:
                    if (!values!.Contains(listId))
                        return;

                    values.Remove(listId);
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
