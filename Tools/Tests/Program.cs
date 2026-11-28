// Tools/Tests/Program.cs
// Verification suite cho Data + Core + Store + SaveManager + GachaController.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CardGame.Core.Common;
using CardGame.Core.Gacha;
using CardGame.Data.Databases;
using CardGame.Data.Definitions;
using CardGame.Store;
using CardGame.Store.Actions;
using CardGame.Store.Persistence;
using CardGame.UI.Controllers;

internal static class TestRunner
{
    private static int _passed;
    private static int _failed;

    private static void Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        string repoRoot  = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string cardsPath = Path.Combine(repoRoot, "StreamingAssets", "Data", "cards.json");
        string gachaPath = Path.Combine(repoRoot, "StreamingAssets", "Data", "gacha_pools.json");

        Run("1. Parse Real JSON (cards.json & gacha_pools.json)", () => TestRealJsonLoading(cardsPath, gachaPath));
        Run("2. Empty Inventory & Sorted View",                 () => TestEmptyInventory(cardsPath));
        Run("3. Pull 1 & Pull 10 Deducts Gems & Updates Pity",  () => TestPullSingleAndTen(cardsPath, gachaPath));
        Run("4. Insufficient Gems For Pull 10 (Atomic Guard)",  () => TestInsufficientGemsOnPullTen(cardsPath, gachaPath));
        Run("5. Duplicate Card Stacking & Intra-Batch IsNew",   () => TestDuplicateCards(cardsPath));
        Run("6. Beginner Banner Discount (720) & MaxUsage=1",   () => TestBeginnerBannerLimit(cardsPath, gachaPath));
        Run("7. Save/Load Roundtrip & Corrupt File Resilience", () => TestSaveLoadPersistence(cardsPath, gachaPath));

        Console.WriteLine();
        Console.WriteLine($"Summary: {_passed} passed, {_failed} failed.");
        Environment.ExitCode = _failed == 0 ? 0 : 1;
    }

    private static void TestRealJsonLoading(string cardsPath, string gachaPath)
    {
        var cardDb  = new CardDatabase();
        var gachaDb = new GachaDatabase();
        cardDb.LoadFromFile(cardsPath);
        gachaDb.LoadFromFile(gachaPath);

        Assert(cardDb.IsLoaded && cardDb.Count == 10, $"Expected 10 cards, got {cardDb.Count}");
        Assert(cardDb.GetCard("card_010")?.Rarity == Rarity.UR, "card_010 should be UR");
        Assert(cardDb.GetCard("card_006")?.Skills[0].Effect?.Percent == 0.3, "card_006 reflectPercent should parse as 0.3");

        Assert(gachaDb.IsLoaded && gachaDb.AllPools.Count == 3, $"Expected 3 pools, got {gachaDb.AllPools.Count}");
        Assert(gachaDb.PityConfig.SoftPityThreshold == 70, "SoftPityThreshold should be 70");
        Assert(gachaDb.PityConfig.HardPityThreshold == 90, "HardPityThreshold should be 90");
        Assert(gachaDb.PityConfig.UrPityThreshold == 180, "UrPityThreshold should be 180");

        var beginner = gachaDb.GetPool("pool_beginner");
        Assert(beginner != null && beginner.MaxUsage == 1, "pool_beginner should have MaxUsage=1");
        Assert(beginner.GetTenPullCost(gachaDb.PityConfig) == 720, "pool_beginner 10-pull cost override should be 720");
    }

    private static void TestEmptyInventory(string cardsPath)
    {
        var (cardDb, gachaDb, player, collection, progress, controller) = CreateFixture(cardsPath, null, 0, seed: 1);
        Assert(collection.UniqueCount == 0, "Initial UniqueCount should be 0");
        Assert(collection.TotalCopies == 0, "Initial TotalCopies should be 0");
        Assert(controller.GetInventorySorted().Count == 0, "Empty inventory sorted list should be empty");
    }

    private static void TestPullSingleAndTen(string cardsPath, string gachaPath)
    {
        var (cardDb, gachaDb, player, collection, progress, controller) = CreateFixture(cardsPath, gachaPath, 2000, seed: 42);

        int playerEventCount     = 0;
        int collectionEventCount = 0;
        int pityEventCount       = 0;
        player.OnPlayerChanged         += _ => playerEventCount++;
        collection.OnCollectionChanged += _ => collectionEventCount++;
        progress.OnPityChanged         += (_, _) => pityEventCount++;

        var res1 = controller.PullSingle("pool_standard");
        Assert(res1.IsOk, $"PullSingle failed: {res1.Error}");
        Assert(res1.Value.Items.Count == 1, "PullSingle should return 1 item");
        Assert(res1.Value.GemSpent == 160, "PullSingle should cost 160 gems");
        Assert(player.Gems == 1840, $"Expected 1840 gems, got {player.Gems}");
        Assert(collection.TotalCopies == 1, "Expected 1 total copy");

        var res10 = controller.PullTen("pool_standard");
        Assert(res10.IsOk, $"PullTen failed: {res10.Error}");
        Assert(res10.Value.Items.Count == 10, "PullTen should return 10 items");
        Assert(res10.Value.GemSpent == 1440, "PullTen should cost 1440 gems");
        Assert(player.Gems == 400, $"Expected 400 gems, got {player.Gems}");
        Assert(collection.TotalCopies == 11, $"Expected 11 total copies, got {collection.TotalCopies}");
        Assert(res10.Value.PityStatus.TotalPulls == 11, $"Expected TotalPulls=11, got {res10.Value.PityStatus.TotalPulls}");
        Assert(playerEventCount == 2 && collectionEventCount == 2 && pityEventCount == 2,
            "Each pull should fire store events once per batch");
    }

    private static void TestInsufficientGemsOnPullTen(string cardsPath, string gachaPath)
    {
        // 1000 gems: đủ quay 1 (160) nhưng KHÔNG đủ quay 10 (1440)
        var (_, _, player, collection, progress, controller) = CreateFixture(cardsPath, gachaPath, 1000, seed: 7);

        var failTen = controller.PullTen("pool_standard");
        Assert(!failTen.IsOk, "PullTen should fail when Gems=1000 < 1440");
        Assert(player.Gems == 1000, "Gems must remain untouched on failed PullTen");
        Assert(collection.TotalCopies == 0, "Collection must remain empty on failed PullTen");
        Assert(controller.GetPityStatus("pool_standard").TotalPulls == 0, "Pity must remain untouched on failed PullTen");

        var okSingle = controller.PullSingle("pool_standard");
        Assert(okSingle.IsOk, "PullSingle should still succeed with 1000 gems");
        Assert(player.Gems == 840, "Gems should be 840 after PullSingle");
    }

    private static void TestDuplicateCards(string cardsPath)
    {
        var cardDb = new CardDatabase();
        cardDb.LoadFromFile(cardsPath);
        var collection = new CollectionStore(cardDb);

        // Giả sử trong 1 lượt quay 10 ra 2 thẻ card_001 mới và 1 thẻ card_002
        var batch1 = collection.Dispatch(new AddCardsAction("card_001", "card_002", "card_001"));
        Assert(batch1.IsOk, "Batch 1 should succeed");
        Assert(batch1.Value[0].IsNew && batch1.Value[0].CopiesAfter == 1, "1st card_001 must be NEW (x1)");
        Assert(batch1.Value[1].IsNew && batch1.Value[1].CopiesAfter == 1, "card_002 must be NEW (x1)");
        Assert(!batch1.Value[2].IsNew && batch1.Value[2].CopiesAfter == 2, "2nd card_001 in same batch must be DUP (x2)");
        Assert(collection.UniqueCount == 2, "UniqueCount must stay 2");
        Assert(collection.TotalCopies == 3, "TotalCopies must be 3");

        // Thêm tiếp card_001
        var batch2 = collection.Dispatch(new AddCardsAction("card_001"));
        Assert(batch2.IsOk && !batch2.Value[0].IsNew && batch2.Value[0].CopiesAfter == 3, "Next card_001 must be x3");
    }

    private static void TestBeginnerBannerLimit(string cardsPath, string gachaPath)
    {
        var (_, _, player, collection, _, controller) = CreateFixture(cardsPath, gachaPath, 2000, seed: 12);

        var first = controller.PullTen("pool_beginner");
        Assert(first.IsOk, $"Beginner 1st pull failed: {first.Error}");
        Assert(first.Value.GemSpent == 720, "Beginner 10-pull should cost 720 gems");
        Assert(first.Value.Items.Any(i => i.Card.Rarity >= Rarity.SR), "Beginner 10-pull guarantees at least 1 SR+");
        Assert(player.Gems == 1280, $"Expected 1280 gems left, got {player.Gems}");

        var second = controller.PullSingle("pool_beginner");
        Assert(!second.IsOk, "Beginner banner must block usage after MaxUsage=1");
        Assert(player.Gems == 1280, "Gems must not be deducted when banner usage limit reached");
        Assert(collection.TotalCopies == 10, "No extra cards added on blocked pull");
    }

    private static void TestSaveLoadPersistence(string cardsPath, string gachaPath)
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"cardgame_test_{Guid.NewGuid():N}.json");
        try
        {
            var cardDb  = new CardDatabase();
            var gachaDb = new GachaDatabase();
            cardDb.LoadFromFile(cardsPath);
            gachaDb.LoadFromFile(gachaPath);

            var p1   = new PlayerStore(new PlayerState { Gems = 2500 });
            var c1   = new CollectionStore(cardDb);
            var pr1  = new ProgressStore();
            var sm1  = new SaveManager(tempFile, p1, c1, pr1);
            var ctrl = new GachaController(cardDb, gachaDb, new GachaSystem(new RngService(55), gachaDb.PityConfig), p1, c1, pr1, sm1);

            var pullRes = ctrl.PullTen("pool_standard");
            Assert(pullRes.IsOk, "Initial pull failed");

            // Load vào bộ Store mới hoàn toàn
            var p2  = new PlayerStore();
            var c2  = new CollectionStore(cardDb);
            var pr2 = new ProgressStore();
            var sm2 = new SaveManager(tempFile, p2, c2, pr2);
            var loadRes = sm2.Load();

            Assert(loadRes.IsOk, $"SaveManager.Load failed: {loadRes.Error}");
            Assert(p2.Gems == p1.Gems, $"Restored gems mismatch: {p2.Gems} vs {p1.Gems}");
            Assert(c2.UniqueCount == c1.UniqueCount && c2.TotalCopies == c1.TotalCopies, "Restored collection mismatch");
            Assert(pr2.GetPityState(gachaDb.GetPool("pool_standard")).TotalPulls == 10, "Restored pity mismatch");

            // Test corrupt save file
            File.WriteAllText(tempFile, "{corrupted json...");
            var corruptRes = sm2.Load();
            Assert(!corruptRes.IsOk, "Corrupt save file should return Result.Fail");
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
            if (File.Exists(tempFile + ".tmp")) File.Delete(tempFile + ".tmp");
        }
    }

    private static (CardDatabase, GachaDatabase, PlayerStore, CollectionStore, ProgressStore, GachaController)
        CreateFixture(string cardsPath, string gachaPath, int gems, int seed)
    {
        var cardDb  = new CardDatabase();
        var gachaDb = new GachaDatabase();
        cardDb.LoadFromFile(cardsPath);
        if (!string.IsNullOrEmpty(gachaPath))
            gachaDb.LoadFromFile(gachaPath);

        var player     = new PlayerStore(new PlayerState { Gems = gems });
        var collection = new CollectionStore(cardDb);
        var progress   = new ProgressStore();
        var gachaSys   = new GachaSystem(new RngService(seed), gachaDb.PityConfig);
        var controller = new GachaController(cardDb, gachaDb, gachaSys, player, collection, progress);
        return (cardDb, gachaDb, player, collection, progress, controller);
    }

    private static void Run(string name, Action body)
    {
        try
        {
            body();
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"[FAIL] {name}: {ex.Message}");
        }
    }

    private static void Assert(bool cond, string message)
    {
        if (!cond) throw new Exception(message);
    }
}
