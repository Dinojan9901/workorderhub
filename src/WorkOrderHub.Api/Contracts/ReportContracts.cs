namespace WorkOrderHub.Api.Contracts;

// One row of the stored procedure dbo.MonthlyPartsCost. The names must match its columns.
public record MonthlyPartsCost(DateOnly Month, int Jobs, int Parts, decimal Cost);
