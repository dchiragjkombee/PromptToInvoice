-- INV-11: filtered, paged invoice list. Every filter is optional (NULL = no filter).
-- @InvoiceNumber matches any part of the number. @Page starts at 1.
-- Client name comes from the buyer snapshot when the invoice was Sent, otherwise from the client.
-- v2: the client must belong to the same user (AUTH-05).
CREATE OR ALTER PROCEDURE dbo.usp_Invoice_Search
    @UserId        nvarchar(450),
    @ClientId      int          = NULL,
    @Status        tinyint      = NULL,
    @FromDate      date         = NULL,
    @ToDate        date         = NULL,
    @InvoiceNumber varchar(20)  = NULL,
    @Page          int          = 1,
    @PageSize      int          = 25
AS
BEGIN
    SET NOCOUNT ON;

    IF @Page < 1 SET @Page = 1;
    IF @PageSize < 1 SET @PageSize = 25;

    SELECT
        i.Id,
        i.InvoiceNumber,
        i.Status,
        i.ClientId,
        COALESCE(i.BuyerName, c.Name) AS ClientName,
        i.IssueDate,
        i.DueDate,
        i.Currency,
        i.Total,
        COUNT(*) OVER () AS TotalCount
    FROM dbo.Invoices AS i
    INNER JOIN dbo.Clients AS c ON c.Id = i.ClientId AND c.UserId = i.UserId
    WHERE i.UserId = @UserId
      AND i.IsDeleted = 0
      AND (@ClientId IS NULL OR i.ClientId = @ClientId)
      AND (@Status IS NULL OR i.Status = @Status)
      AND (@FromDate IS NULL OR i.IssueDate >= @FromDate)
      AND (@ToDate IS NULL OR i.IssueDate <= @ToDate)
      AND (@InvoiceNumber IS NULL OR i.InvoiceNumber LIKE '%' + @InvoiceNumber + '%')
    ORDER BY i.IssueDate DESC, i.Id DESC
    OFFSET (@Page - 1) * @PageSize ROWS FETCH NEXT @PageSize ROWS ONLY
    OPTION (RECOMPILE);
END
