using Shared.Contracts.Enums;

namespace Shared.Contracts.Seed;

public static class DemoOrders
{
    public const int Days = 42;
    public const int TargetCount = 150;
    public const int FirstOrderNumber = 1000;
    public const string OrderNumberPrefix = "FO-";
    public const string CustomerCancelNote = "Cancelled by customer";
    public static readonly TimeSpan RatingDelay = TimeSpan.FromMinutes(40);

    private const int RandomSeed = 2026;

    private static readonly (int Hour, int Weight)[] Hours =
    [
        (11, 3), (12, 9), (13, 10), (14, 5), (15, 2), (16, 2),
        (17, 3), (18, 6), (19, 10), (20, 9), (21, 5), (22, 2)
    ];

    private static readonly int[] CustomerWeights = [5, 3, 3, 2, 2];

    private static readonly Dictionary<string, int> Popularity = new()
    {
        ["Classic Cheeseburger"] = 14,
        ["Margherita"] = 12,
        ["Pepperoni"] = 11,
        ["Truffle Parmesan Fries"] = 10,
        ["Smoky Bacon Double"] = 8,
        ["Crispy Chicken Tenders"] = 8,
        ["Chicken Caesar Salad"] = 7,
        ["BBQ Chicken"] = 7,
        ["Fresh Mint Lemonade"] = 7,
        ["Wasel Signature Burger"] = 6,
        ["Shish Tawook Skewers"] = 6,
        ["Iced Latte"] = 6,
        ["Tiramisu"] = 5,
        ["Chocolate Fudge Cake"] = 5
    };

    private static readonly Dictionary<string, double> Quality = new()
    {
        ["Classic Cheeseburger"] = 4.7,
        ["Tiramisu"] = 4.8,
        ["Margherita"] = 4.6,
        ["Truffle Parmesan Fries"] = 4.5,
        ["Slider Duo"] = 3.4,
        ["Garden Crunch Salad"] = 3.6,
        ["Iced Lemon Tea"] = 3.8
    };

    private static readonly string[] Notes =
    [
        "No onions please.",
        "Extra napkins please.",
        "Please ring the bell twice.",
        "Sauce on the side please.",
        "Please call when you arrive.",
        "Cutlery for two please."
    ];

    private static readonly string[] RejectionReasons =
    [
        "Sorry, we ran out of some ingredients for this order.",
        "The kitchen is too busy right now, please try again later.",
        "We are closing early today, sorry for the trouble."
    ];

    private static readonly Dictionary<int, string[]> Comments = new()
    {
        [5] =
        [
            "Absolutely delicious, will order again!",
            "Best one I've had in Beirut.",
            "Arrived hot and tasted amazing.",
            "Perfect every single time.",
            "Generous portion and super fresh."
        ],
        [4] =
        [
            "Really good, just a little late.",
            "Tasty and well packed.",
            "Very good, would love a bit more sauce.",
            "Fresh and filling."
        ],
        [3] =
        [
            "It was okay, nothing special.",
            "Decent but a bit cold on arrival.",
            "Average, expected more for the price."
        ],
        [2] =
        [
            "Too salty for my taste.",
            "Portion was smaller than expected.",
            "Arrived cold and soggy."
        ],
        [1] =
        [
            "Not what I ordered, very disappointed.",
            "Cold and dry, would not order again."
        ]
    };

    public static IReadOnlyList<DemoOrder> Generate(DateTime utcNow, TimeZoneInfo restaurantTimeZone)
    {
        var random = new Random(RandomSeed);
        DateTime localToday = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), restaurantTimeZone).Date;

        List<DateTime> placedTimes = PlacedTimes(random, localToday, restaurantTimeZone);

        return placedTimes
            .Select((placedAt, index) => NewOrder(random, FirstOrderNumber + index, placedAt))
            .ToList();
    }

    private static List<DateTime> PlacedTimes(Random random, DateTime localToday, TimeZoneInfo zone)
    {
        double[] weights = Enumerable.Range(1, Days)
            .Select(daysAgo => DayWeight(localToday.AddDays(-daysAgo), daysAgo))
            .ToArray();
        double scale = TargetCount / weights.Sum();

        var times = new List<DateTime>();
        for (int daysAgo = 1; daysAgo <= Days; daysAgo++)
        {
            DateTime day = localToday.AddDays(-daysAgo);
            int count = (int)Math.Floor(weights[daysAgo - 1] * scale + random.NextDouble());
            for (int i = 0; i < count; i++)
            {
                int hour = Pick(random, Hours.Select(h => h.Hour).ToArray(), Hours.Select(h => h.Weight).ToArray());
                DateTime local = DateTime.SpecifyKind(day.AddHours(hour).AddMinutes(random.Next(60)), DateTimeKind.Unspecified);
                times.Add(TimeZoneInfo.ConvertTimeToUtc(local, zone));
            }
        }

        times.Sort();
        return times;
    }

    private static double DayWeight(DateTime day, int daysAgo)
    {
        double weekday = day.DayOfWeek switch
        {
            DayOfWeek.Saturday or DayOfWeek.Sunday => 1.6,
            DayOfWeek.Friday => 1.3,
            _ => 1.0
        };
        double growth = 1.0 + 0.5 * (Days - daysAgo) / (Days - 1);
        return weekday * growth;
    }

    private static DemoOrder NewOrder(Random random, int number, DateTime placedAt)
    {
        DemoCustomer customer = Pick(random, DemoMenu.Customers.ToArray(), CustomerWeights);
        DeliveryType deliveryType = random.NextDouble() < 0.65 ? DeliveryType.Delivery : DeliveryType.Pickup;
        PaymentMethod paymentMethod = random.NextDouble() < 0.6 ? PaymentMethod.Online : PaymentMethod.Cash;
        List<DemoOrderItem> items = NewItems(random, number);
        string? notes = random.NextDouble() < 0.18 ? Notes[random.Next(Notes.Length)] : null;

        double outcome = random.NextDouble();
        OrderStatus status = outcome switch
        {
            < 0.06 => OrderStatus.Cancelled,
            < 0.12 => OrderStatus.Rejected,
            _ => OrderStatus.Delivered
        };

        var history = new List<DemoStatusChange> { Change(number, 0, OrderStatus.Placed, placedAt, null, byStaff: false) };
        DemoPayment? payment = null;
        DateTime? eta = null;
        string? rejectionReason = null;

        switch (status)
        {
            case OrderStatus.Cancelled:
                history.Add(Change(number, 1, OrderStatus.Cancelled, placedAt.AddMinutes(random.Next(1, 4)), CustomerCancelNote, byStaff: false));
                break;
            case OrderStatus.Rejected:
                rejectionReason = RejectionReasons[random.Next(RejectionReasons.Length)];
                history.Add(Change(number, 1, OrderStatus.Rejected, placedAt.AddMinutes(random.Next(2, 7)), rejectionReason, byStaff: true));
                break;
            default:
                DateTime acceptFrom = placedAt;
                if (paymentMethod == PaymentMethod.Online)
                {
                    DateTime paidAt = placedAt.AddMinutes(random.Next(1, 3)).AddSeconds(random.Next(60));
                    payment = new DemoPayment(DemoSeedIds.Payment(number), $"cs_demo_{number}", paidAt);
                    acceptFrom = paidAt;
                }

                (eta, history) = DeliveredHistory(random, number, history, acceptFrom, deliveryType);
                break;
        }

        List<DemoRating> ratings = status == OrderStatus.Delivered && random.NextDouble() < 0.55
            ? NewRatings(random, number, items, history[^1].ChangedAt)
            : [];

        return new DemoOrder(
            DemoSeedIds.Order(number),
            $"{OrderNumberPrefix}{number}",
            customer,
            deliveryType,
            deliveryType == DeliveryType.Delivery ? customer.Address : null,
            notes,
            paymentMethod,
            status,
            eta,
            rejectionReason,
            payment,
            items,
            history,
            ratings);
    }

    private static (DateTime Eta, List<DemoStatusChange> History) DeliveredHistory(
        Random random,
        int number,
        List<DemoStatusChange> history,
        DateTime acceptFrom,
        DeliveryType deliveryType)
    {
        DateTime accepted = acceptFrom.AddMinutes(random.Next(2, 7));
        DateTime eta = deliveryType == DeliveryType.Delivery
            ? accepted.AddMinutes(random.Next(35, 51))
            : accepted.AddMinutes(random.Next(20, 31));
        DateTime preparing = accepted.AddMinutes(random.Next(2, 6));
        DateTime ready = preparing.AddMinutes(random.Next(12, 23));

        history.Add(Change(number, 1, OrderStatus.Accepted, accepted, null, byStaff: true));
        history.Add(Change(number, 2, OrderStatus.Preparing, preparing, null, byStaff: true));
        history.Add(Change(number, 3, OrderStatus.Ready, ready, null, byStaff: true));

        if (deliveryType == DeliveryType.Delivery)
        {
            DateTime outForDelivery = ready.AddMinutes(random.Next(2, 7));
            history.Add(Change(number, 4, OrderStatus.OutForDelivery, outForDelivery, null, byStaff: true));
            history.Add(Change(number, 5, OrderStatus.Delivered, outForDelivery.AddMinutes(random.Next(10, 23)), null, byStaff: true));
        }
        else
        {
            history.Add(Change(number, 4, OrderStatus.Delivered, ready.AddMinutes(random.Next(5, 16)), null, byStaff: true));
        }

        return (eta, history);
    }

    private static List<DemoOrderItem> NewItems(Random random, int number)
    {
        DemoDish[] dishes = DemoMenu.Dishes.ToArray();
        int[] weights = dishes.Select(d => Popularity.GetValueOrDefault(d.Name, 3)).ToArray();
        int lines = Pick(random, [1, 2, 3], [35, 40, 25]);

        var chosen = new List<DemoDish>();
        while (chosen.Count < lines)
        {
            DemoDish dish = Pick(random, dishes, weights);
            if (!chosen.Contains(dish))
            {
                chosen.Add(dish);
            }
        }

        return chosen
            .Select((dish, line) => new DemoOrderItem(
                DemoSeedIds.OrderItem(number, line),
                dish,
                Pick(random, [1, 2, 3], [75, 20, 5]),
                dish.Extras
                    .Where(_ => random.NextDouble() < 0.2)
                    .Select(e => new DemoOrderItemExtra(DemoSeedIds.OrderItemExtra(number, line, e.Name), e.Name, e.Price))
                    .ToList()))
            .ToList();
    }

    private static List<DemoRating> NewRatings(Random random, int number, List<DemoOrderItem> items, DateTime deliveredAt)
    {
        var ratings = new List<DemoRating>();
        foreach (DemoDish dish in items.Select(i => i.Dish))
        {
            if (random.NextDouble() >= 0.8)
            {
                continue;
            }

            double noise = (random.NextDouble() + random.NextDouble() - 1.0) * 1.6;
            int stars = Math.Clamp((int)Math.Round(Quality.GetValueOrDefault(dish.Name, 4.2) + noise), 1, 5);
            string? comment = random.NextDouble() < 0.6 ? Comments[stars][random.Next(Comments[stars].Length)] : null;
            ratings.Add(new DemoRating(DemoSeedIds.Rating(number, dish.Id), dish.Id, stars, comment, deliveredAt + RatingDelay));
        }

        return ratings;
    }

    private static DemoStatusChange Change(int number, int step, OrderStatus status, DateTime changedAt, string? note, bool byStaff) =>
        new(DemoSeedIds.StatusChange(number, step), status, changedAt, note, byStaff);

    private static T Pick<T>(Random random, T[] values, int[] weights)
    {
        int roll = random.Next(weights.Sum());
        for (int i = 0; i < values.Length; i++)
        {
            roll -= weights[i];
            if (roll < 0)
            {
                return values[i];
            }
        }

        return values[^1];
    }
}
