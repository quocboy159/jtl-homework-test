using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.Data.SqlTypes;

namespace Check.Data;

public sealed class Customer
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required Address Address { get; set; }
    public List<Order> Orders { get; set; } = [];
}

[ComplexType]
public sealed class Address
{
    public required string City { get; set; }
    public required string PostalCode { get; set; }
}

public sealed class Order
{
    public int Id { get; set; }
    public required string Number { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public decimal Amount { get; set; }
    public List<OrderLine> Lines { get; set; } = [];
}

public sealed class OrderLine
{
    public required string Sku { get; set; }
    public int Quantity { get; set; }
}

public sealed class Shipment
{
    public int Id { get; set; }
    public required string Number { get; set; }
    public int? OrderId { get; set; }
    public required string Carrier { get; set; }
}

public abstract class Product
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required ProductDetails Details { get; set; }
}

public sealed class PhysicalProduct : Product
{
    public decimal WeightKg { get; set; }
}

public sealed class DigitalProduct : Product
{
    public required string DownloadUrl { get; set; }
}

[ComplexType]
public sealed class ProductDetails
{
    public string? Description { get; set; }
    public string? Manufacturer { get; set; }
}

public sealed class CatalogItem
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public SqlVector<float> Embedding { get; set; }
    public string? Metadata { get; set; }
}

public sealed class Employee
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
}
