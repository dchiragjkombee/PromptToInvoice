namespace PromptToInvoice.Domain.Shared;

/// <summary>PDF page size chosen in the business profile (OUT-05).</summary>
public enum PageSize : byte
{
    A4 = 1,
    UsLetter = 2,
}

/// <summary>Date format chosen in the business profile (OUT-05).</summary>
public enum DateFormat : byte
{
    MonthDayYear = 1, // MM/dd/yyyy
    DayMonthYear = 2, // dd/MM/yyyy
    Iso = 3,          // yyyy-MM-dd
}

/// <summary>Percent or fixed-amount discount (INV-10).</summary>
public enum DiscountType : byte
{
    Percent = 1,
    Amount = 2,
}
