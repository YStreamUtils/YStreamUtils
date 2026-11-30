using System.Collections.Concurrent;
using System.Runtime.Serialization;
using System.Text.Json.Serialization;
using JetBrains.Annotations;
using YStreamUtils.Core.Models;
using YStreamUtils.Core.Services.Stream;

namespace YStreamUtils.Core.Events;

public static class Events
{
    public static readonly ConcurrentDictionary<string, Type> KnownTypeRegistry = new(
        new Dictionary<string, Type>
        {
            // APPLICATION EVENTS
            { EventKey.All, typeof(object) },
            { EventKey.ApplicationLog, typeof(string) },
            { EventKey.PluginsChanged, typeof(EmptyStruct) },
            { EventKey.LibraryChanged, typeof(EmptyStruct) },
            { EventKey.ManualInvoke, typeof(ManualInvokePayload) },
            
            // STREAM EVENTS
            { EventKey.StreamChatMessage, typeof(StreamChatMessageEvent) },
            { EventKey.YoutubeSuperChat, typeof(StreamSuperChatMessageEvent) },
            { EventKey.StreamDiscovered, typeof(StreamDiscoveredEvent) },
            { EventKey.StreamRemoved, typeof(StreamRemovedEvent) },
            { EventKey.StreamMetrics, typeof(StreamMetricsEvent) },
            
            // AUDIO EVENTS
            { EventKey.AudioPlay, typeof(AudioPlayPayload) },
            { EventKey.AudioSkip, typeof(AudioClipEventPayload) },
            { EventKey.AudioClear, typeof(AudioClipEventPayload) },
            { EventKey.AudioEnded, typeof(AudioClipEventPayload) },
        });
}

[UsedImplicitly]
public enum StreamEventName
{
    [EnumMember(Value = "chat")] Chat,
    [EnumMember(Value = "superchat")] SuperChat,
    [EnumMember(Value = "cheer")] Cheer,
}

public interface IStreamEventData { }

public record StreamEventEnvelope<TSelf, TData>
    where TSelf : StreamEventEnvelope<TSelf, TData>, new()
{
    [UsedImplicitly]     
    public Platform Platform { get; init; }

    [UsedImplicitly] 
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? Timestamp { get; init; }

    [UsedImplicitly]
    public TData Data { get; init; } = default!;

    public static TSelf Create(Platform platform, TData data) => new()
    {
        Platform = platform,
        Timestamp = DateTime.UtcNow,
        Data = data
    };
}

public readonly record struct EmptyStruct : IStreamEventData;

[UsedImplicitly]
public readonly record struct BaseUserData(
    string AuthorId,
    string Author,
    string? AuthorColor
);

[UsedImplicitly]
public readonly record struct StreamDiscoveredEvent(StreamInfo StreamInfo) : IStreamEventData;

[UsedImplicitly]
public readonly record struct StreamRemovedEvent(StreamInfo StreamInfo) : IStreamEventData;

[UsedImplicitly]
public readonly record struct StreamChatMessageData(
    BaseUserData User,
    string MessageId,
    string Message,
    string LiveChatId
) : IStreamEventData;
public record StreamChatMessageEvent : StreamEventEnvelope<StreamChatMessageEvent, StreamChatMessageData>;

[UsedImplicitly]
public readonly record struct StreamSuperChatMessageData(
    BaseUserData User,
    string MessageId,
    string Message,
    string LiveChatId,
    string Amount
) : IStreamEventData;
public record StreamSuperChatMessageEvent : StreamEventEnvelope<StreamSuperChatMessageEvent, StreamSuperChatMessageData>;

[UsedImplicitly]
public readonly record struct StreamCheerMessageData(
    BaseUserData User,
    long Bits
) : IStreamEventData;
public record StreamCheerMessageEvent : StreamEventEnvelope<StreamCheerMessageEvent, StreamCheerMessageData>;

[UsedImplicitly]
public readonly record struct StreamMetricsEvent(string VideoId, string Viewers) : IStreamEventData;

[UsedImplicitly]
public readonly record struct AudioPlayPayload(string ClipId, string AudioBase64);

[UsedImplicitly]
public readonly record struct AudioClipEventPayload(string ClipId);

[UsedImplicitly]
public readonly record struct ManualInvokePayload(string ScriptId);
