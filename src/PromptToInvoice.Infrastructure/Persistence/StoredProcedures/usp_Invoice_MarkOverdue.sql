-- INV-09: marks Sent invoices as Overdue once the due date has passed in the user's timezone.
-- The background job calls this once per timezone in use, passing that timezone's local date.
-- Status values: 2 = Sent, 4 = Overdue.
CREATE OR ALTER PROCEDURE dbo.usp_Invoice_MarkOverdue
    @TimeZoneId nvarchar(64),
    @LocalToday date
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE i
    SET i.Status = 4,
        i.UpdatedAt = SYSUTCDATETIME()
    FROM dbo.Invoices AS i
    INNER JOIN dbo.BusinessProfiles AS p ON p.UserId = i.UserId
    WHERE p.TimeZoneId = @TimeZoneId
      AND i.Status = 2
      AND i.DueDate < @LocalToday
      AND i.IsDeleted = 0;

    SELECT @@ROWCOUNT AS UpdatedCount;
END
