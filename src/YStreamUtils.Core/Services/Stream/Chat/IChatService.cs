namespace YStreamUtils.Core.Services.Stream.Chat;

public interface IChatService
{
    public Task StartChatStream(string videoId, CancellationToken token = default);
}