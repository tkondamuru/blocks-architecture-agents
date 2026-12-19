namespace Blocks.Model;

/// A ready-made model so the canvas can be tried without calling the LLM.
public static class Sample
{
    public static ArchitectureModel ECommerce() => new()
    {
        Name = "E-commerce",
        Complexity = "balanced",
        Boundaries =
        [
            new() { Id = "azure", Name = "Azure", Kind = "network" },
            new() { Id = "fe", Name = "Frontend container", Kind = "container", Parent = "azure" },
            new() { Id = "be", Name = "Backend containers", Kind = "container", Parent = "azure" },
            new() { Id = "onprem", Name = "On-prem", Kind = "network" },
        ],
        Components =
        [
            new() { Id = "shopper", Name = "Shopper", Type = "client", Tech = "Browser" },
            new() { Id = "web", Name = "Web App", Type = "frontend", Tech = "Blazor", Boundary = "fe" },
            new() { Id = "api-gw", Name = "API Gateway", Type = "gateway", Tech = "YARP", Boundary = "be" },
            new() { Id = "catalog", Name = "Catalog Svc", Type = "service", Tech = "ASP.NET Core", Boundary = "be" },
            new() { Id = "order", Name = "Order Svc", Type = "service", Tech = "ASP.NET Core", Boundary = "be" },
            new() { Id = "bus", Name = "Order Events", Type = "queue", Tech = "Azure Service Bus", Boundary = "azure" },
            new() { Id = "oracle", Name = "Oracle DB", Type = "database", Tech = "Oracle 19c", Boundary = "onprem" },
            new() { Id = "payments", Name = "Payments", Type = "external", Tech = "Stripe" },
        ],
        Connections =
        [
            new() { Id = "c1", From = "shopper", To = "web", Kind = "sync", Protocol = "HTTPS" },
            new() { Id = "c2", From = "web", To = "api-gw", Kind = "sync", Protocol = "REST" },
            new() { Id = "c3", From = "api-gw", To = "catalog", Kind = "sync" },
            new() { Id = "c4", From = "api-gw", To = "order", Kind = "sync" },
            new() { Id = "c5", From = "catalog", To = "oracle", Kind = "sync", Protocol = "SQL" },
            new() { Id = "c6", From = "order", To = "oracle", Kind = "sync", Protocol = "SQL" },
            new() { Id = "c7", From = "order", To = "payments", Kind = "sync", Protocol = "REST" },
            new() { Id = "c8", From = "order", To = "bus", Kind = "async", Label = "OrderPlaced" },
        ],
        Flows =
        [
            new()
            {
                Id = "place-order", Name = "Place order",
                Steps =
                [
                    new() { Conn = "c1", Note = "Shopper submits cart" }, new() { Conn = "c2" }, new() { Conn = "c4" },
                    new() { Conn = "c7", Note = "Charge card" }, new() { Conn = "c6", Note = "Save order" },
                    new() { Conn = "c8", Note = "Publish event" },
                ],
            },
        ],
    };
}
