-- Made-up data to try the reports: 100,000 jobs over three years, 2024 to 2026.
-- That is far more than a small company has. It is large on purpose, so the effect of an index can be measured.
-- Each run makes the same data: every value comes from a row number, not from a random function,
-- and each INSERT has an ORDER BY. Without it SQL Server may give out the ids in any order.
-- Run it with:  powershell -ExecutionPolicy Bypass -File scripts/load-sample-data.ps1
SET NOCOUNT ON;
SET XACT_ABORT ON;   -- any error undoes everything

IF EXISTS (SELECT 1 FROM dbo.WorkOrders WHERE CreatedBy = N'sample-data')
BEGIN
    PRINT 'The sample data is already there. Nothing changed.';
    RETURN;
END;

BEGIN TRANSACTION;

DECLARE @Jobs int = 100000;
DECLARE @Start datetime2 = '2024-01-01';
DECLARE @Minutes int = DATEDIFF(MINUTE, @Start, '2027-01-01');   -- the jobs are spread over this time

-- 1. People and parts. GENERATE_SERIES(1, 200) is a list of the numbers 1 to 200.
INSERT INTO dbo.Customers (Name, Phone, Address)
SELECT CONCAT(N'Sample Customer ', FORMAT(value, '000')), N'0110000000', CONCAT(value, N' Test Street')
FROM GENERATE_SERIES(1, 200) ORDER BY value;

INSERT INTO dbo.Technicians (Name, Phone, IsActive)
SELECT CONCAT(N'Sample Technician ', FORMAT(value, '00')), N'0110000001', 1
FROM GENERATE_SERIES(1, 20) ORDER BY value;

INSERT INTO dbo.Parts (PartNumber, Name, UnitPrice)
SELECT CONCAT(N'SAMPLE-', FORMAT(value, '000')), CONCAT(N'Sample part ', value), 500 + value * 50
FROM GENERATE_SERIES(1, 100) ORDER BY value;

-- The new rows may not start at id 1, so give each one a number (N) that we can count with.
SELECT Id, ROW_NUMBER() OVER (ORDER BY Id) AS N INTO #Customers FROM dbo.Customers WHERE Name LIKE N'Sample Customer %';
SELECT Id, ROW_NUMBER() OVER (ORDER BY Id) AS N INTO #Technicians FROM dbo.Technicians WHERE Name LIKE N'Sample Technician %';
SELECT Id, UnitPrice, ROW_NUMBER() OVER (ORDER BY Id) AS N INTO #Parts FROM dbo.Parts WHERE PartNumber LIKE N'SAMPLE-%';

-- 2. Jobs. Old jobs are finished: 8 of 100 cancelled, the rest completed.
--    The newest 600 are in every status. One of 1,000 old jobs was forgotten and is still open.
INSERT INTO dbo.WorkOrders (CustomerId, TechnicianId, Description, Status, CreatedAt, CreatedBy, DueAt, CompletedAt)
SELECT c.Id,
       CASE WHEN s.Status = N'New' THEN NULL ELSE t.Id END,
       CONCAT(N'Sample job ', n.value),
       s.Status,
       d.CreatedAt,
       N'sample-data',
       DATEADD(DAY, 1 + n.value % 5, d.CreatedAt),
       CASE WHEN s.Status = N'Completed' THEN DATEADD(HOUR, 4 + n.value % 130, d.CreatedAt) END
FROM GENERATE_SERIES(1, @Jobs) AS n
CROSS APPLY (SELECT DATEADD(MINUTE, CAST(n.value AS bigint) * @Minutes / @Jobs, @Start) AS CreatedAt) AS d
CROSS APPLY (SELECT CASE
                 WHEN n.value % 1000 = 0 THEN N'Assigned'
                 WHEN n.value > @Jobs - 600 THEN CHOOSE(1 + n.value % 4, N'New', N'Assigned', N'InProgress', N'Completed')
                 WHEN n.value % 100 < 8 THEN N'Cancelled'
                 ELSE N'Completed'
             END AS Status) AS s
JOIN #Customers AS c ON c.N = 1 + n.value % 200
JOIN #Technicians AS t ON t.N = 1 + n.value % 20
ORDER BY n.value;

SELECT Id, Status, CreatedAt, ROW_NUMBER() OVER (ORDER BY Id) AS N
INTO #Jobs FROM dbo.WorkOrders WHERE CreatedBy = N'sample-data';

-- 3. Stock. First every part arrives, then the jobs take parts.
INSERT INTO dbo.StockMovements (PartId, WorkOrderId, Type, Quantity, UnitPrice, CreatedAt, CreatedBy)
SELECT Id, NULL, N'Received', 10000, UnitPrice, @Start, N'sample-data' FROM #Parts ORDER BY Id;

-- Two of three jobs take one kind of part, and a part was 5% cheaper for each year back.
INSERT INTO dbo.StockMovements (PartId, WorkOrderId, Type, Quantity, UnitPrice, CreatedAt, CreatedBy)
SELECT p.Id, j.Id, N'Reserved', -(1 + j.N % 3),
       ROUND(p.UnitPrice * (1 - 0.05 * (2026 - YEAR(j.CreatedAt))), 2),
       DATEADD(HOUR, 1, j.CreatedAt), N'sample-data'
FROM #Jobs AS j
JOIN #Parts AS p ON p.N = 1 + j.N % 100
WHERE j.Status <> N'New' AND j.N % 3 <> 0
ORDER BY j.Id;

-- One of five jobs takes a second kind of part.
INSERT INTO dbo.StockMovements (PartId, WorkOrderId, Type, Quantity, UnitPrice, CreatedAt, CreatedBy)
SELECT p.Id, j.Id, N'Reserved', -1,
       ROUND(p.UnitPrice * (1 - 0.05 * (2026 - YEAR(j.CreatedAt))), 2),
       DATEADD(HOUR, 2, j.CreatedAt), N'sample-data'
FROM #Jobs AS j
JOIN #Parts AS p ON p.N = 1 + (j.N / 7) % 100
WHERE j.Status <> N'New' AND j.N % 5 = 0
ORDER BY j.Id;

-- Cancelled jobs give everything back, like the API does it.
INSERT INTO dbo.StockMovements (PartId, WorkOrderId, Type, Quantity, UnitPrice, CreatedAt, CreatedBy)
SELECT m.PartId, m.WorkOrderId, N'Released', -m.Quantity, m.UnitPrice, DATEADD(HOUR, 3, j.CreatedAt), N'sample-data'
FROM dbo.StockMovements AS m
JOIN #Jobs AS j ON j.Id = m.WorkOrderId
WHERE j.Status = N'Cancelled'
ORDER BY m.Id;

-- 4. Check the result before keeping it: no sample part may have less than zero.
IF EXISTS (SELECT 1 FROM dbo.StockMovements WHERE CreatedBy = N'sample-data' GROUP BY PartId HAVING SUM(Quantity) < 0)
    THROW 50001, 'The sample data would make a stock negative.', 1;

COMMIT;

SELECT Status, COUNT(*) AS Jobs FROM dbo.WorkOrders WHERE CreatedBy = N'sample-data' GROUP BY Status ORDER BY Jobs DESC;
SELECT COUNT(*) AS StockLines FROM dbo.StockMovements WHERE CreatedBy = N'sample-data';
