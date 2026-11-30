using NSubstitute;
using RabbitMQ.Client;
using Shared.Contracts.Messages;
using Shared.Contracts.Messaging;
using Shared.Messaging;
using Shouldly;

namespace FoodOrdering.UnitTests.Messaging;

public class RabbitMqTopologyTests
{
    private const string Exchange = "food.events";
    private const string DeadLetterExchange = "test.dlx";

    [Fact]
    public void Bindings_ShouldHaveExactlyOneBindingForEveryMessageType()
    {
        IEnumerable<Type> messageTypes = typeof(MessageBase).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(MessageBase)) && !t.IsAbstract);

        RabbitMqTopology.Bindings.Select(b => b.MessageType).ShouldBe(messageTypes, ignoreOrder: true);
    }

    [Fact]
    public void Bindings_ShouldUseEachQueueAndRoutingKeyOnlyOnce()
    {
        RabbitMqTopology.Bindings.Select(b => b.Queue).ShouldBeUnique();
        RabbitMqTopology.Bindings.Select(b => b.RoutingKey).ShouldBeUnique();
    }

    [Theory]
    [InlineData(typeof(OrderPlaced), "admin.")]
    [InlineData(typeof(PaymentCompleted), "admin.")]
    [InlineData(typeof(OrderCancelled), "admin.")]
    [InlineData(typeof(DishRated), "admin.")]
    [InlineData(typeof(OrderStatusChanged), "client.")]
    [InlineData(typeof(MenuItemUpdated), "client.")]
    public void Bindings_ShouldRouteEachMessageToTheQueueOfTheReceivingApp(Type messageType, string queuePrefix)
    {
        RabbitMqTopology.Bindings.Single(b => b.MessageType == messageType).Queue.ShouldStartWith(queuePrefix);
    }

    [Fact]
    public void RoutingKeyFor_ShouldReturnTheRoutingKey_WhenTheMessageIsKnown()
    {
        RabbitMqTopology.RoutingKeyFor(typeof(OrderStatusChanged)).ShouldBe(RoutingKeys.OrderStatusChanged);
    }

    [Fact]
    public void RoutingKeyFor_ShouldThrow_WhenTheTypeHasNoBinding()
    {
        Should.Throw<ArgumentException>(() => RabbitMqTopology.RoutingKeyFor(typeof(string)));
    }

    [Fact]
    public async Task DeclareAsync_ShouldDeclareADurableTopicExchange()
    {
        IChannel channel = Substitute.For<IChannel>();

        await RabbitMqTopology.DeclareAsync(channel, Exchange);

        await channel.Received(1).ExchangeDeclareAsync(
            Exchange, ExchangeType.Topic, Arg.Is(true), Arg.Is(false),
            Arg.Any<IDictionary<string, object?>>(), Arg.Any<bool>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeclareAsync_ShouldDeclareSixDurableQueuesBoundToTheExchange()
    {
        IChannel channel = Substitute.For<IChannel>();

        await RabbitMqTopology.DeclareAsync(channel, Exchange);

        foreach (QueueBinding binding in RabbitMqTopology.Bindings)
        {
            await channel.Received(1).QueueDeclareAsync(
                binding.Queue, Arg.Is(true), Arg.Is(false), Arg.Is(false),
                Arg.Any<IDictionary<string, object?>>(), Arg.Any<bool>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
            await channel.Received(1).QueueBindAsync(
                binding.Queue, Exchange, binding.RoutingKey,
                Arg.Any<IDictionary<string, object?>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }

        await channel.Received(6).QueueDeclareAsync(
            Arg.Is<string>(queue => !queue.EndsWith(".error")), Arg.Any<bool>(), Arg.Any<bool>(), Arg.Any<bool>(),
            Arg.Any<IDictionary<string, object?>>(), Arg.Any<bool>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeclareAsync_ShouldDeclareADurableDirectDeadLetterExchange()
    {
        IChannel channel = Substitute.For<IChannel>();

        await RabbitMqTopology.DeclareAsync(channel, Exchange, DeadLetterExchange);

        await channel.Received(1).ExchangeDeclareAsync(
            DeadLetterExchange, ExchangeType.Direct, Arg.Is(true), Arg.Is(false),
            Arg.Any<IDictionary<string, object?>>(), Arg.Any<bool>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeclareAsync_ShouldGiveEveryMainQueueTheTwoDeadLetterArguments()
    {
        IChannel channel = Substitute.For<IChannel>();

        await RabbitMqTopology.DeclareAsync(channel, Exchange, DeadLetterExchange);

        foreach (QueueBinding binding in RabbitMqTopology.Bindings)
        {
            await channel.Received(1).QueueDeclareAsync(
                binding.Queue, Arg.Is(true), Arg.Is(false), Arg.Is(false),
                Arg.Is<IDictionary<string, object?>>(arguments =>
                    arguments.Count == 2
                    && (string?)arguments["x-dead-letter-exchange"] == DeadLetterExchange
                    && (string?)arguments["x-dead-letter-routing-key"] == binding.Queue),
                Arg.Any<bool>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }
    }

    [Fact]
    public async Task DeclareAsync_ShouldDeclareADurableErrorQueueBoundToTheDeadLetterExchangeForEveryMainQueue()
    {
        IChannel channel = Substitute.For<IChannel>();

        await RabbitMqTopology.DeclareAsync(channel, Exchange, DeadLetterExchange);

        foreach (QueueBinding binding in RabbitMqTopology.Bindings)
        {
            string errorQueue = $"{binding.Queue}.error";
            await channel.Received(1).QueueDeclareAsync(
                errorQueue, Arg.Is(true), Arg.Is(false), Arg.Is(false),
                Arg.Any<IDictionary<string, object?>>(), Arg.Any<bool>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
            await channel.Received(1).QueueBindAsync(
                errorQueue, DeadLetterExchange, binding.Queue,
                Arg.Any<IDictionary<string, object?>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        }
    }

    [Fact]
    public async Task DeclareAsync_ShouldUseFoodDlx_WhenNoDeadLetterExchangeIsGiven()
    {
        IChannel channel = Substitute.For<IChannel>();

        await RabbitMqTopology.DeclareAsync(channel, Exchange);

        await channel.Received(1).ExchangeDeclareAsync(
            "food.dlx", ExchangeType.Direct, Arg.Is(true), Arg.Is(false),
            Arg.Any<IDictionary<string, object?>>(), Arg.Any<bool>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(QueueNames.AdminOrderPlaced, "admin.order-placed.error")]
    [InlineData(QueueNames.ClientMenuItemUpdated, "client.menu-item-updated.error")]
    public void ErrorQueueFor_ShouldAddErrorToTheQueueName(string queue, string expected)
    {
        QueueNames.ErrorQueueFor(queue).ShouldBe(expected);
    }
}
