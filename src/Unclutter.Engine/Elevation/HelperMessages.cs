using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;
using Unclutter.Core;
using Unclutter.Core.Cleanup;
using Unclutter.Core.Leftovers;
using Unclutter.Core.Uninstall;

namespace Unclutter.Engine.Elevation;

/// <summary>A request from the app's window to the elevated helper.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type", UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(UninstallRequest), "uninstall")]
[JsonDerivedType(typeof(CleanRequest), "clean")]
[JsonDerivedType(typeof(CancelRequest), "cancel")]
public abstract record HelperRequest(int Id);

/// <summary>Uninstall an app installed for all users. The helper finds the app and its uninstaller itself.</summary>
public sealed record UninstallRequest(int Id, string AppId, bool WithWindow, HelperSettings Settings) : HelperRequest(Id);

/// <summary>Remove leftovers that need administrator rights. The helper checks every item again.</summary>
public sealed record CleanRequest(int Id, IReadOnlyList<LeftoverItem> Items, HelperSettings Settings) : HelperRequest(Id);

/// <summary>Stop waiting for the uninstaller started by request <see cref="HelperRequest.Id"/>.</summary>
public sealed record CancelRequest(int Id) : HelperRequest(Id);

/// <summary>An answer from the elevated helper, for the request with the same id.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type", UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(UninstallResponse), "uninstall")]
[JsonDerivedType(typeof(CleanResponse), "clean")]
[JsonDerivedType(typeof(ErrorResponse), "error")]
public abstract record HelperResponse(int Id);

public sealed record UninstallResponse(int Id, UninstallResult Result) : HelperResponse(Id);

public sealed record CleanResponse(int Id, CleanupResult Result) : HelperResponse(Id);

/// <summary>The helper refused the request or could not do it.</summary>
public sealed record ErrorResponse(int Id, string Message) : HelperResponse(Id);

/// <summary>The user's choices that change how the helper works. Built-in protection applies whatever is sent.</summary>
public sealed record HelperSettings(bool QuietUninstall, bool UseRecycleBin, bool BackUpRegistry, IReadOnlyList<string> ProtectedApps)
{
    public static HelperSettings From(UnclutterOptions options) =>
        new(options.QuietUninstall, options.UseRecycleBin, options.BackUpRegistry, options.ProtectedApps);

    public void ApplyTo(UnclutterOptions options)
    {
        // The window never sends work in dry-run mode, so the helper always does it for real.
        options.DryRun = false;
        options.QuietUninstall = QuietUninstall;
        options.UseRecycleBin = UseRecycleBin;
        options.BackUpRegistry = BackUpRegistry;
        options.ProtectedApps = ProtectedApps;
    }
}

/// <summary>
/// Reads and writes messages as frames: a 4-byte length, then that many bytes of JSON. A frame that is too long, cut
/// short or not a known message ends the session.
/// </summary>
public static class HelperChannel
{
    /// <summary>The largest frame accepted; a long list of leftovers fits easily.</summary>
    public const int MaxFrameBytes = 4 * 1024 * 1024;

    private static readonly JsonSerializerOptions Json = new()
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public static Task WriteAsync(Stream stream, HelperRequest message, CancellationToken cancellationToken) =>
        WriteFrameAsync(stream, JsonSerializer.SerializeToUtf8Bytes(message, Json), cancellationToken);

    public static Task WriteAsync(Stream stream, HelperResponse message, CancellationToken cancellationToken) =>
        WriteFrameAsync(stream, JsonSerializer.SerializeToUtf8Bytes(message, Json), cancellationToken);

    /// <summary>Returns the next request, or null when the other side closed the pipe.</summary>
    /// <exception cref="InvalidDataException">The frame is not a valid request.</exception>
    public static async Task<HelperRequest?> ReadRequestAsync(Stream stream, CancellationToken cancellationToken) =>
        await ReadFrameAsync(stream, cancellationToken) is { } frame ? Parse<HelperRequest>(frame) : null;

    /// <summary>Returns the next response, or null when the other side closed the pipe.</summary>
    /// <exception cref="InvalidDataException">The frame is not a valid response.</exception>
    public static async Task<HelperResponse?> ReadResponseAsync(Stream stream, CancellationToken cancellationToken) =>
        await ReadFrameAsync(stream, cancellationToken) is { } frame ? Parse<HelperResponse>(frame) : null;

    private static T Parse<T>(byte[] frame)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(frame, Json) ?? throw new InvalidDataException("The message is empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("The message is not valid.", ex);
        }
    }

    private static async Task WriteFrameAsync(Stream stream, byte[] payload, CancellationToken cancellationToken)
    {
        if (payload.Length > MaxFrameBytes)
        {
            throw new InvalidDataException("The message is too long.");
        }

        var frame = new byte[4 + payload.Length];
        BinaryPrimitives.WriteInt32LittleEndian(frame, payload.Length);
        payload.CopyTo(frame, 4);
        await stream.WriteAsync(frame, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    private static async Task<byte[]?> ReadFrameAsync(Stream stream, CancellationToken cancellationToken)
    {
        var header = new byte[4];
        if (!await ReadExactlyOrEndAsync(stream, header, cancellationToken))
        {
            return null;
        }

        var length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length is <= 0 or > MaxFrameBytes)
        {
            throw new InvalidDataException("The message length is not valid.");
        }

        var payload = new byte[length];
        if (!await ReadExactlyOrEndAsync(stream, payload, cancellationToken))
        {
            throw new InvalidDataException("The message was cut short.");
        }

        return payload;
    }

    /// <summary>False when the stream ended before the first byte.</summary>
    private static async Task<bool> ReadExactlyOrEndAsync(Stream stream, byte[] buffer, CancellationToken cancellationToken)
    {
        var read = 0;
        while (read < buffer.Length)
        {
            var count = await stream.ReadAsync(buffer.AsMemory(read), cancellationToken);
            if (count == 0)
            {
                return read == 0 ? false : throw new InvalidDataException("The message was cut short.");
            }

            read += count;
        }

        return true;
    }
}
