-- INV-02 / INV-03: returns the next invoice number for a user and issue-date year.
-- Must be called inside the transaction that marks the invoice Sent.
-- UPDLOCK + HOLDLOCK serialise concurrent callers, so numbers never repeat and have no gaps.
CREATE OR ALTER PROCEDURE dbo.usp_InvoiceNumber_Next
    @UserId nvarchar(450),
    @Year   smallint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Next int;

    IF NOT EXISTS (SELECT 1
                   FROM dbo.InvoiceNumberSequences WITH (UPDLOCK, HOLDLOCK)
                   WHERE UserId = @UserId AND [Year] = @Year)
    BEGIN
        INSERT INTO dbo.InvoiceNumberSequences (UserId, [Year], LastNumber)
        VALUES (@UserId, @Year, 0);
    END

    UPDATE dbo.InvoiceNumberSequences
    SET @Next = LastNumber = LastNumber + 1
    WHERE UserId = @UserId AND [Year] = @Year;

    SELECT @Next AS NextNumber;
END
