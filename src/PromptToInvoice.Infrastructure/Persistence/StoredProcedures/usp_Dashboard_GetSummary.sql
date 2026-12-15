-- DASH-01: billed, paid, unpaid and overdue totals, one row per currency.
-- Status values: 1 Draft, 2 Sent, 3 Paid, 4 Overdue, 5 Cancelled. Drafts and Cancelled are not billed.
-- A Sent invoice whose due date is before @Today counts as overdue even if the job has not run yet.
CREATE OR ALTER PROCEDURE dbo.usp_Dashboard_GetSummary
    @UserId nvarchar(450),
    @Today  date
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        i.Currency,
        SUM(i.Total) AS Billed,
        SUM(CASE WHEN i.Status = 3 THEN i.Total ELSE 0 END) AS Paid,
        SUM(CASE WHEN i.Status IN (2, 4) THEN i.Total ELSE 0 END) AS Unpaid,
        SUM(CASE WHEN i.Status = 4 OR (i.Status = 2 AND i.DueDate < @Today) THEN i.Total ELSE 0 END) AS Overdue,
        COUNT(*) AS InvoiceCount
    FROM dbo.Invoices AS i
    WHERE i.UserId = @UserId
      AND i.IsDeleted = 0
      AND i.Status IN (2, 3, 4)
    GROUP BY i.Currency
    ORDER BY i.Currency;
END
