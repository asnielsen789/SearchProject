namespace Shared.Pipeline;

public record FileDiscoveredMessage(string FilePath, string CreationTime);

public record FileExtractedMessage(string FilePath, string CreationTime, string[] Words);
