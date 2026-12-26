using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace WorkOrderHub.Api.Data;

// SQL Server's datetime2 does not remember that a time is UTC. This marks it as UTC again when it is read,
// so the JSON ends with "Z" and a browser does not read it as local time.
public class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    toDatabase => toDatabase,
    fromDatabase => DateTime.SpecifyKind(fromDatabase, DateTimeKind.Utc));
