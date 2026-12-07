// StockService.PublicApi: the publisher owns the contract. Consumers reference this project;
// they never copy the record (namespace + type name are the message identity).
namespace StockService.PublicApi;

// Event: past tense, ids and codes only. No email, address or other personal data.
public sealed record StockReservationFailedEvent(
    string OrderId,
    IReadOnlyList<StockReservationFailure> Failures,
    DateTime FailedAt);

// ErrorCode reuses the service's error codes, e.g. "Stocks.ProductNotFound", "Stocks.InsufficientStocks".
public sealed record StockReservationFailure(string Product, string ErrorCode);
