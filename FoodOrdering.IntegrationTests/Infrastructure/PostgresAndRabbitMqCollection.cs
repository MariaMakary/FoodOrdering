namespace FoodOrdering.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class PostgresAndRabbitMqCollection : ICollectionFixture<PostgresFixture>, ICollectionFixture<RabbitMqFixture>
{
    public const string Name = "PostgresAndRabbitMq";
}
