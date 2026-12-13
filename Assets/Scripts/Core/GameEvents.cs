using System;

namespace MeowAndDough
{
    /// <summary>Player mistakes the manager reacts to and the day evaluation counts.</summary>
    public enum MistakeKind { WrongOrder, BurntFood, WrongToppings }

    /// <summary>
    /// Central event hub. Managers never reference each other for notifications; they raise
    /// and listen to events here. This keeps UI, data and game logic separate.
    /// Always unsubscribe in OnDisable.
    /// </summary>
    public static class GameEvents
    {
        // ---- Game flow ----
        public static event Action<GameState, GameState> StateChanged;   // from, to
        public static event Action<int> DayStarted;                       // day number
        public static event Action<DayResult> DayEnded;
        public static event Action<int, int> ClockChanged;                // hour (0-23), minute
        public static event Action<int> CoinsChanged;                     // cents
        public static event Action<float> SatisfactionChanged;            // 0-100

        // ---- Customers & orders ----
        public static event Action<Customer> CustomerArrived;
        public static event Action<Customer> CustomerOrderUpdated;
        public static event Action<Customer, int> CustomerServed;         // customer, payout cents
        public static event Action<Customer> CustomerGaveUp;              // patience ran out

        // ---- Trash ----
        public static event Action<int, int> TrashChanged;                // count, capacity
        public static event Action<bool> TrashFullChanged;
        public static event Action TrashRejected;                         // tried to add while full
        public static event Action TrashOverflow;                         // full for too long -> flies
        public static event Action FoodBurnt;
        public static event Action<RecipeData> CookingStarted;
        public static event Action<RecipeData> FoodReady;
        public static event Action<RecipeData> FoodPickedUp;
        public static event Action<RecipeData> DishPlacedOnTray;
        public static event Action DoughPlaced;
        public static event Action DoughConsumed;
        /// <summary>Food went into the bin: raw dough / pizza from the board (null), or a dish (its recipe).</summary>
        public static event Action<RecipeData> FoodDiscarded;
        public static event Action PlatePrepared;

        public static event Action<MistakeKind> MistakeMade;              // reported by stations / serving

        // ---- Flies ----
        public static event Action<int> FlyEventStarted;                  // number of flies
        public static event Action<int> FlySquashed;                      // flies remaining
        public static event Action FlyEventCleared;

        // ---- Shop ----
        public static event Action<UpgradeData, int> UpgradePurchased;    // upgrade, new level

        public static void RaiseStateChanged(GameState from, GameState to) => StateChanged?.Invoke(from, to);
        public static void RaiseDayStarted(int day) => DayStarted?.Invoke(day);
        public static void RaiseDayEnded(DayResult r) => DayEnded?.Invoke(r);
        public static void RaiseClockChanged(int h, int m) => ClockChanged?.Invoke(h, m);
        public static void RaiseCoinsChanged(int cents) => CoinsChanged?.Invoke(cents);
        public static void RaiseSatisfactionChanged(float percent) => SatisfactionChanged?.Invoke(percent);

        public static void RaiseCustomerArrived(Customer c) => CustomerArrived?.Invoke(c);
        public static void RaiseCustomerOrderUpdated(Customer c) => CustomerOrderUpdated?.Invoke(c);
        public static void RaiseCustomerServed(Customer c, int payout) => CustomerServed?.Invoke(c, payout);
        public static void RaiseCustomerGaveUp(Customer c) => CustomerGaveUp?.Invoke(c);

        public static void RaiseTrashChanged(int count, int capacity) => TrashChanged?.Invoke(count, capacity);
        public static void RaiseTrashFullChanged(bool full) => TrashFullChanged?.Invoke(full);
        public static void RaiseTrashRejected() => TrashRejected?.Invoke();
        public static void RaiseTrashOverflow() => TrashOverflow?.Invoke();
        public static void RaiseFoodBurnt() => FoodBurnt?.Invoke();
        public static void RaiseCookingStarted(RecipeData recipe) => CookingStarted?.Invoke(recipe);
        public static void RaiseFoodReady(RecipeData recipe) => FoodReady?.Invoke(recipe);
        public static void RaiseFoodPickedUp(RecipeData recipe) => FoodPickedUp?.Invoke(recipe);
        public static void RaiseDishPlacedOnTray(RecipeData recipe) => DishPlacedOnTray?.Invoke(recipe);
        public static void RaiseDoughPlaced() => DoughPlaced?.Invoke();
        public static void RaiseDoughConsumed() => DoughConsumed?.Invoke();
        public static void RaiseFoodDiscarded(RecipeData recipe) => FoodDiscarded?.Invoke(recipe);
        public static void RaisePlatePrepared() => PlatePrepared?.Invoke();
        public static void RaiseMistakeMade(MistakeKind kind) => MistakeMade?.Invoke(kind);

        public static void RaiseFlyEventStarted(int n) => FlyEventStarted?.Invoke(n);
        public static void RaiseFlySquashed(int remaining) => FlySquashed?.Invoke(remaining);
        public static void RaiseFlyEventCleared() => FlyEventCleared?.Invoke();

        public static void RaiseUpgradePurchased(UpgradeData u, int level) => UpgradePurchased?.Invoke(u, level);
    }
}
