using System.Text.Json;
using System.Text.Json.Serialization;

namespace LoRaP2P.Monitor;

internal sealed class CaptureFile : IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string path;
    private readonly FileStream writerLock;

    private CaptureFile(string path, FileStream writerLock)
    {
        this.path = path;
        this.writerLock = writerLock;
    }

    public static async Task<CaptureFile> OpenAsync(string path, CancellationToken cancellationToken)
    {
        path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var capture = new CaptureFile(path, new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
        try
        {
            if (File.Exists(path))
            {
                await capture.CopyRecordsAsync(null, cancellationToken);
            }
            else
            {
                await capture.AppendAsync([], cancellationToken);
            }

            return capture;
        }
        catch
        {
            await capture.DisposeAsync();
            throw;
        }
    }

    public async Task AppendAsync(IReadOnlyCollection<CaptureEntry> entries, CancellationToken cancellationToken)
    {
        var temporaryPath = Path.Combine(Path.GetDirectoryName(this.path)!, $".{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, useAsync: true))
            {
                await using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
                writer.WriteStartArray();
                if (File.Exists(this.path))
                {
                    await this.CopyRecordsAsync(writer, cancellationToken);
                }

                foreach (var entry in entries)
                {
                    JsonSerializer.Serialize(writer, entry, JsonOptions);
                    if (writer.BytesPending >= 64 * 1024)
                    {
                        await writer.FlushAsync(cancellationToken);
                    }
                }

                writer.WriteEndArray();
                await writer.FlushAsync(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, this.path, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    public ValueTask DisposeAsync() => this.writerLock.DisposeAsync();

    private async Task CopyRecordsAsync(Utf8JsonWriter? writer, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(this.path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
        EnsureArrayRoot(stream, cancellationToken);
        await foreach (var record in JsonSerializer.DeserializeAsyncEnumerable<JsonElement>(stream, cancellationToken: cancellationToken))
        {
            if (record.ValueKind != JsonValueKind.Object)
            {
                throw new JsonException("The capture file must contain a JSON array of objects.");
            }

            if (writer is not null)
            {
                record.WriteTo(writer);
                if (writer.BytesPending >= 64 * 1024)
                {
                    await writer.FlushAsync(cancellationToken);
                }
            }
        }
    }

    private static void EnsureArrayRoot(Stream stream, CancellationToken cancellationToken)
    {
        var firstByte = stream.ReadByte();
        if (firstByte == 0xEF && stream.ReadByte() == 0xBB && stream.ReadByte() == 0xBF)
        {
            firstByte = stream.ReadByte();
        }

        while (firstByte is ' ' or '\t' or '\r' or '\n')
        {
            cancellationToken.ThrowIfCancellationRequested();
            firstByte = stream.ReadByte();
        }

        if (firstByte != '[')
        {
            throw new JsonException("The capture file must contain a JSON array of objects.");
        }

        stream.Position = 0;
    }
}
