-- DASH-02: billed and paid totals per month (by issue date) for one currency.
-- Every month in the range is returned, including months with no invoices.
-- @FromMonth / @ToMonth may be any day in the month; they are normalised to the first day.
CREATE OR ALTER PROCEDURE dbo.usp_Dashboard_GetMonthly
    @UserId    nvarchar(450),
    @Currency  char(3),
    @FromMonth date,
    @ToMonth   date
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @From date = DATEFROMPARTS(YEAR(@FromMonth), MONTH(@FromMonth), 1);
    DECLARE @To   date = DATEFROMPARTS(YEAR(@ToMonth), MONTH(@ToMonth), 1);

    WITH Months AS (
        SELECT @From AS MonthStart
        UNION ALL
        SELECT DATEADD(MONTH, 1, MonthStart) FROM Months WHERE MonthStart < @To
    ),
    Totals AS (
        SELECT
            DATEFROMPARTS(YEAR(i.IssueDate), MONTH(i.IssueDate), 1) AS MonthStart,
            SUM(i.Total) AS Billed,
            SUM(CASE WHEN i.Status = 3 THEN i.Total ELSE 0 END) AS Paid
        FROM dbo.Invoices AS i
        WHERE i.UserId = @UserId
          AND i.Currency = @Currency
          AND i.IsDeleted = 0
          AND i.Status IN (2, 3, 4)
          AND i.IssueDate >= @From
          AND i.IssueDate < DATEADD(MONTH, 1, @To)
        GROUP BY DATEFROMPARTS(YEAR(i.IssueDate), MONTH(i.IssueDate), 1)
    )
    SELECT
        m.MonthStart,
        COALESCE(t.Billed, 0) AS Billed,
        COALESCE(t.Paid, 0) AS Paid
    FROM Months AS m
    LEFT JOIN Totals AS t ON t.MonthStart = m.MonthStart
    ORDER BY m.MonthStart
    OPTION (MAXRECURSION 1200);
END
