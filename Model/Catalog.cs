namespace Blocks.Model;

/// Common building blocks you can mark as "already exists" from the catalog pop-up.
/// Picking one puts it on the diagram (locked) without calling a model; anything not here is
/// "(agent adds it)", and the Architect adds and binds it on the next change.
public static class Catalog
{
    public record Item(string Group, string Id, string Name, string Type, string Tech);

    public static readonly string[] Groups = ["Edge & gateway", "Identity & security", "Data", "Messaging", "Compute", "External"];

    public static readonly Item[] Items =
    [
        new("Edge & gateway", "front-door",   "Front Door",      "gateway",  "Azure Front Door"),
        new("Edge & gateway", "waf",          "WAF",             "gateway",  "Azure WAF"),
        new("Edge & gateway", "app-gateway",  "App Gateway",     "gateway",  "Azure Application Gateway"),
        new("Edge & gateway", "apim",         "API Management",  "gateway",  "Azure API Management"),
        new("Edge & gateway", "vpn-gateway",  "VPN Gateway",     "gateway",  "Azure VPN Gateway"),
        new("Edge & gateway", "expressroute", "ExpressRoute",    "gateway",  "Azure ExpressRoute"),

        new("Identity & security", "entra-id",  "Entra ID",      "external", "Microsoft Entra ID"),
        new("Identity & security", "b2c",       "Customer login","external", "Entra External ID"),
        new("Identity & security", "key-vault", "Key Vault",     "service",  "Azure Key Vault"),

        new("Data", "oracle-db",    "Oracle DB",     "database", "Oracle"),
        new("Data", "sql-db",       "SQL Database",  "database", "Azure SQL"),
        new("Data", "sql-server",   "SQL Server",    "database", "SQL Server"),
        new("Data", "postgres",     "PostgreSQL",    "database", "Azure PostgreSQL"),
        new("Data", "cosmos-db",    "Cosmos DB",     "database", "Azure Cosmos DB"),
        new("Data", "redis",        "Redis Cache",   "cache",    "Azure Redis"),
        new("Data", "blob-storage", "Blob Storage",  "storage",  "Azure Blob Storage"),

        new("Messaging", "service-bus", "Service Bus", "queue", "Azure Service Bus"),
        new("Messaging", "event-hubs",  "Event Hubs",  "queue", "Azure Event Hubs"),
        new("Messaging", "event-grid",  "Event Grid",  "queue", "Azure Event Grid"),
        new("Messaging", "kafka",       "Kafka",       "queue", "Apache Kafka"),

        new("Compute", "aks",            "AKS",            "service",  "Azure Kubernetes Service"),
        new("Compute", "container-apps", "Container Apps", "service",  "Azure Container Apps"),
        new("Compute", "app-service",    "App Service",    "service",  "Azure App Service"),
        new("Compute", "functions",      "Functions",      "function", "Azure Functions"),
        new("Compute", "vm",             "Virtual Machine","service",  "Azure VM"),

        new("External", "sap",        "SAP",        "external", "SAP"),
        new("External", "salesforce", "Salesforce", "external", "Salesforce"),
        new("External", "stripe",     "Stripe",     "external", "Stripe"),
        new("External", "sendgrid",   "SendGrid",   "external", "SendGrid"),
    ];

    public static Item? Find(string id) => Items.FirstOrDefault(i => i.Id == id);

    /// The component on the diagram that already is this block, if any: same id, or its name/tech mentions the block
    /// ("Azure Application Gateway (WAF)" is the WAF). Picking the tile then locks that one instead of adding a duplicate.
    public static Component? Match(ArchitectureModel m, Item i) =>
        m.Components.FirstOrDefault(c => c.Id == i.Id)
        ?? m.Components.FirstOrDefault(c => Mentions(c.Tech, i.Tech) || Mentions(c.Name, i.Name) || Mentions(c.Tech, i.Name) || Mentions(c.Name, i.Tech));

    static bool Mentions(string? text, string term) =>
        text != null && System.Text.RegularExpressions.Regex.IsMatch(text, $@"\b{System.Text.RegularExpressions.Regex.Escape(term)}\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
}
