namespace WorkOrderHub.Api.Contracts;

public record HistoryResponse(DateTime CreatedAt, string CreatedBy, IReadOnlyList<ChangeResponse> Changes);

public record ChangeResponse(DateTime ChangedAt, string ChangedBy, string Field, string? OldValue, string? NewValue);
