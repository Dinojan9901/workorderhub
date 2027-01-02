-- The query behind GET /api/reports/late-jobs: the first page of 20, longest waiting first.
-- It is run 6 times. The first run may still read from the disk, so compare runs 2 to 6.
SET NOCOUNT ON;
SET STATISTICS IO, TIME ON;
GO
SELECT * FROM dbo.LateJobs ORDER BY DueAt, WorkOrderId OFFSET 0 ROWS FETCH NEXT 20 ROWS ONLY;
GO 6
