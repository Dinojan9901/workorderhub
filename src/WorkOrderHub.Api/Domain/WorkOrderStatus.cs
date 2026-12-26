using System.Text.Json.Serialization;

namespace WorkOrderHub.Api.Domain;

// In JSON the status is text ("InProgress"), not a number that nobody can read.
[JsonConverter(typeof(JsonStringEnumConverter<WorkOrderStatus>))]
public enum WorkOrderStatus
{
    New,
    Assigned,
    InProgress,
    Completed,
    Cancelled
}
