using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ValheimInventory
{
    // Restrict synchronous ground pickup and recognized ordinary container UI transfers.
    // Includes ordinary-container Take All. Never change dimensions or the item list.
    // New-item crafting has a conservative preflight; upgrades only prefer safe placement.
    // Grave recovery prefers ordinary cells but never restricts native capacity.
    // Never intercept save/load or alter the underlying inventory dimensions.
    internal sealed class PickupReservation : IDisposable
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string PatchId = InventoryPlugin.Guid + ".pickupreservation";
        private static PickupReservation current;
        [ThreadStatic] private static int depth;
        [ThreadStatic] private static int chestDepth;
        [ThreadStatic] private static int explicitChestDepth;
        [ThreadStatic] private static int batchChestDepth;
        [ThreadStatic] private static int craftDepth;
        [ThreadStatic] private static int graveDepth;
        private enum TransferScope { None, Chest, ExplicitChest, BatchChest, Grave }
        [ThreadStatic] private static UpgradeContext upgradeContext;
        private sealed class UpgradeContext
        {
            internal readonly int Width, Height, PreferredCell;
            internal UpgradeContext(int width, int height, int preferredCell)
            { Width = width; Height = height; PreferredCell = preferredCell; }
        }
        private struct CraftScope
        {
            internal bool Entered;
            internal UpgradeContext PreviousUpgrade;
        }
        private FieldInfo craftRecipe, craftUpgrade, multiCrafting, multiAmount;
        private bool loggedUnknownCraft, loggedCraftFallback;
        private bool loggedChestScope, loggedBatchPosition;
        private readonly InventoryPlugin plugin;
        private readonly Action<string> warn, log;
        private Harmony harmony;
        private bool loggedBlocked;
        private static FieldInfo worldLevel;
        internal PickupReservation(InventoryPlugin plugin, Action<string> warn, Action<string> log)
        { this.plugin = plugin; this.warn = warn; this.log = log; }

        private static MethodInfo Exact(Type type, string name, Type result, params Type[] args)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                var m = t.GetMethod(name, Flags | BindingFlags.DeclaredOnly, null, args, null);
                if (m != null && m.ReturnType == result && !m.IsStatic) return m;
            }
            return null;
        }
        private void Patch(MethodBase method, string prefix = null, string postfix = null, string finalizer = null)
        {
            HarmonyMethod P(string name) => name == null ? null : new HarmonyMethod(
                typeof(PickupReservation).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic));
            harmony.Patch(method, prefix: P(prefix), postfix: P(postfix), finalizer: P(finalizer));
        }

        internal void Install()
        {
            try
            {
                var auto = typeof(Player).GetMethods(Flags).Where(m => m.Name == "AutoPickup" && !m.IsStatic).ToArray();
                var manual = typeof(Humanoid).GetMethods(Flags).Where(m => m.Name == "Pickup" && !m.IsStatic &&
                    m.GetParameters().Any(p => p.ParameterType == typeof(UnityEngine.GameObject) || p.ParameterType == typeof(ItemDrop))).ToArray();
                var find = Exact(typeof(Inventory), "FindEmptySlot", typeof(Vector2i), typeof(bool));
                var empty = Exact(typeof(Inventory), "GetEmptySlots", typeof(int));
                var have = Exact(typeof(Inventory), "HaveEmptySlot", typeof(bool));
                var can = Exact(typeof(Inventory), "CanAddItem", typeof(bool), typeof(ItemDrop.ItemData), typeof(int));
                var add = Exact(typeof(Inventory), "AddItem", typeof(bool), typeof(ItemDrop.ItemData));
                worldLevel = typeof(ItemDrop.ItemData).GetField("m_worldLevel", Flags);
                if (auto.Length != 1 || find == null || empty == null || can == null || add == null)
                {
                    warn($"Pickup reservation unavailable: auto={auto.Length}, find={find != null}, empty={empty != null}, can={can != null}, add={add != null}");
                    return;
                }
                harmony = new Harmony(PatchId);
                current = this;
                Patch(find, postfix: nameof(FindPostfix));
                Patch(empty, postfix: nameof(EmptyPostfix));
                if (have != null) Patch(have, postfix: nameof(HavePostfix));
                Patch(can, postfix: nameof(CanPostfix));
                Patch(add, prefix: nameof(AddPrefix));
                Patch(auto[0], prefix: nameof(EnterPickup), finalizer: nameof(ExitPickup));
                foreach (var m in manual) Patch(m, prefix: nameof(EnterPickup), finalizer: nameof(ExitPickup));
                log($"Pickup reservation installed: automatic={auto[0]}, manual={manual.Length}, find={find}, can={can}, add={add}, worldLevel={worldLevel != null}");
                InstallChest();
                InstallTakeAll();
                InstallCraft();
                InstallContainerTakeAll();
            }
            catch (Exception e) { warn("Pickup reservation installation failed: " + e); Dispose(); }
        }

        private void InstallChest()
        {
            // Patch only callbacks verified in Valheim 1.0.32. The original drag
            // handler continues to validate explicit drops and perform equip actions.
            var callbacks = typeof(InventoryGui).GetMethods(Flags)
                .Where(m => !m.IsStatic && m.ReturnType == typeof(void) &&
                    (m.Name == "OnSelectedItem" || m.Name == "OnReleasedItem") &&
                    DragCallbackSignature.PositionIndex(m.GetParameters(), typeof(InventoryGrid),
                        typeof(ItemDrop.ItemData), typeof(Vector2i)) >= 0).ToArray();
            if (callbacks.Count(m => m.Name == "OnSelectedItem") != 1 ||
                callbacks.Count(m => m.Name == "OnReleasedItem") != 1)
            { warn("Chest reservation unavailable: unknown UI callback signatures."); return; }
            foreach (var callback in callbacks)
                Patch(callback, prefix: nameof(EnterChest), finalizer: nameof(ExitTransfer));
            log("Chest reservation installed: " + string.Join(" | ", callbacks.Select(m => m.ToString())));
        }

        private void InstallTakeAll()
        {
            var method = Exact(typeof(InventoryGui), "OnTakeAll", typeof(void));
            if (method == null) warn("Take All reservation: unknown OnTakeAll signature.");
            else
            {
                Patch(method, prefix: nameof(EnterTakeAll), finalizer: nameof(ExitTransfer));
                log("Take All reservation installed: " + method);
            }
            // Native MoveAll can try the source item's exact coordinates
            // before a generic FindEmptySlot search. Reject just that empty
            // reserved position. The original bulk-transfer code handles the
            // fallback and never loses ownership of a rejected source item.
            int guarded=0;
            foreach(var m in typeof(Inventory).GetMethods(Flags).Where(m=>!m.IsStatic &&
                m.Name=="AddItem" && m.ReturnType==typeof(bool)))
            {
                var ps=m.GetParameters();
                if(ps.Length>=4 && ps[0].ParameterType==typeof(ItemDrop.ItemData) &&
                    ps[1].ParameterType==typeof(int) && ps[2].ParameterType==typeof(int) &&
                    ps[3].ParameterType==typeof(int) &&
                    (ps.Length==4 || (ps.Length==5 && ps[4].ParameterType==typeof(bool))))
                {
                    Patch(m,prefix:nameof(BatchAddPositionPrefix));
                    guarded++;
                    log("Take All positional guard: "+m);
                }
                else if(ps.Length==2 && ps[0].ParameterType==typeof(ItemDrop.ItemData) &&
                    ps[1].ParameterType==typeof(Vector2i))
                {
                    Patch(m,prefix:nameof(BatchAddVectorPrefix));
                    guarded++;
                    log("Take All positional guard: "+m);
                }
            }
            // Some supported game builds also expose the positional native
            // MoveItemToThis overload. Guard at its entry before source mutation.
            var move=Exact(typeof(Inventory),"MoveItemToThis",typeof(bool),
                typeof(Inventory),typeof(ItemDrop.ItemData),typeof(int),typeof(int),typeof(int));
            if(move!=null)
            {
                Patch(move,prefix:nameof(BatchMovePositionPrefix));
                guarded++;
                log("Take All positional guard: "+move);
            }
            if(guarded==0) warn("Take All reservation: positional transfer API unrecognized; native fallback preserved.");
        }

        private void InstallContainerTakeAll()
        {
            // The initial interaction can request a network response; scoping
            // only InventoryGui.OnTakeAll would miss the later transaction.
            // Classify both ordinary containers and graves at the real callback.
            try
            {
                var take = Exact(typeof(Container), "TakeAll", typeof(bool), typeof(Humanoid));
                var response = Exact(typeof(Container), "RPC_TakeAllResponse", typeof(void), typeof(long), typeof(bool));
                if (take != null) Patch(take, prefix: nameof(EnterContainerTakeAll), finalizer: nameof(ExitTransfer));
                else warn("Take All reservation: unknown Container.TakeAll signature; native behavior preserved.");
                if (response != null) Patch(response, prefix: nameof(EnterContainerResponse), finalizer: nameof(ExitTransfer));
                else warn("Take All reservation: unknown RPC_TakeAllResponse signature; native behavior preserved.");
                log($"Grave reservation installed: TakeAll={take != null}, RPC response={response != null}; ordinary Take All uses the same scoped callbacks.");
            }
            catch (Exception e) { warn("Take All / grave reservation hook unavailable: " + e); }
        }

        private void InstallCraft()
        {
            var methods = typeof(InventoryGui).GetMethods(Flags).Where(m => !m.IsStatic &&
                m.Name == "DoCrafting" && m.ReturnType == typeof(void) &&
                m.GetParameters().Length >= 1 && m.GetParameters()[0].ParameterType == typeof(Player)).ToArray();
            craftRecipe = typeof(InventoryGui).GetField("m_craftRecipe", Flags);
            craftUpgrade = typeof(InventoryGui).GetField("m_craftUpgradeItem", Flags);
            multiCrafting = typeof(InventoryGui).GetField("m_multiCrafting", Flags);
            multiAmount = typeof(InventoryGui).GetField("m_multiCraftAmount", Flags);
            if (methods.Length != 1 || craftRecipe == null || craftRecipe.FieldType != typeof(Recipe) ||
                craftUpgrade == null || craftUpgrade.FieldType != typeof(ItemDrop.ItemData))
            { warn("Craft reservation unavailable: unknown crafting API."); return; }
            Patch(methods[0], prefix: nameof(EnterCraft), finalizer: nameof(ExitCraft));
            log($"Craft reservation installed: {methods[0]}, batch={multiCrafting != null && multiAmount != null}");
        }

        private void UnknownCraft(string reason)
        {
            if (loggedUnknownCraft) return;
            loggedUnknownCraft = true;
            warn("Craft reservation: native behavior preserved for unsupported recipe/API: " + reason);
        }

        private static void BeginCraft(UpgradeContext context, out CraftScope state)
        {
            state = new CraftScope { Entered = true, PreviousUpgrade = upgradeContext };
            upgradeContext = context;
            craftDepth++;
        }

        private static bool EnterCraft(InventoryGui __instance, Player __0, out CraftScope __state)
        {
            __state = default;
            var owner = current;
            if (owner == null || !owner.plugin.AnyReservationEnabled || __0 == null ||
                !ReferenceEquals(__0, Player.m_localPlayer)) return true;
            try
            {
                // An upgrade may change the existing item in place or replace it.
                // Never demand an extra ordinary cell or deny a native addition.
                var upgrade = owner.craftUpgrade.GetValue(__instance) as ItemDrop.ItemData;
                if (upgrade != null)
                {
                    var personal = __0.GetInventory();
                    if (personal == null || !personal.GetAllItems().Any(i => ReferenceEquals(i, upgrade)) ||
                        !ReadGrid(personal, out _, out int width, out int height))
                    { owner.UnknownCraft("upgrade target not in local inventory or unsupported grid"); return true; }
                    if(!owner.PlacementMask(personal,width,height).Any(v=>v)) return true;
                    var pos = upgrade.m_gridPos;
                    int kind = (__0.IsItemEquiped(upgrade) || upgrade.m_equipped)
                        ? EquipmentArrange.EquipmentKind(upgrade) : -1;
                    int preferred = owner.plugin.ReservationEnabled?ReservationPolicy.PreferredUpgradeCell(width, height, pos.x, pos.y, kind):pos.y*width+pos.x;
                    owner.log($"Upgrade reservation: native capacity preserved; original=({pos.x},{pos.y}), preferred={preferred}.");
                    BeginCraft(new UpgradeContext(width, height, preferred), out __state);
                    return true;
                }
                var recipe = owner.craftRecipe.GetValue(__instance) as Recipe;
                if (recipe == null) return true;
                if (!(EquipmentPreview.Read(recipe, "m_requireOnlyOneIngredient") is bool variable) || variable)
                { owner.UnknownCraft("variable ingredient output"); return true; }
                var prefab = EquipmentPreview.Read(recipe, "m_item") as ItemDrop;
                var item = EquipmentPreview.Read(prefab, "m_itemData") as ItemDrop.ItemData;
                if (item == null || item.m_shared == null ||
                    !(EquipmentPreview.Read(recipe, "m_amount") is int amount))
                { owner.UnknownCraft("missing result quantity"); return true; }
                int multiplier = 1;
                if (owner.multiCrafting != null || owner.multiAmount != null)
                {
                    if (owner.multiCrafting == null || owner.multiAmount == null ||
                        !(owner.multiCrafting.GetValue(__instance) is bool batch))
                    { owner.UnknownCraft("batch fields"); return true; }
                    if (batch)
                    {
                        if (!(owner.multiAmount.GetValue(__instance) is int n) || n < 1)
                        { owner.UnknownCraft("batch amount"); return true; }
                        multiplier = n;
                    }
                }
                var inv = __0.GetInventory();
                if (inv == null || !ReadGrid(inv, out var occupied, out int w, out int h))
                    return true;
                int required = ReservationPolicy.RequiredCraftCells(amount, multiplier, item.m_shared.m_maxStackSize);
                if (required < 1)
                { owner.UnknownCraft("invalid output capacity"); return true; }
                var reserved=owner.PlacementMask(inv,w,h);
                if(!reserved.Any(v=>v)) return true;
                int empty = ReservationPolicy.CountAvailable(occupied,reserved);
                // Only count cells already empty. Do not predict ingredient consumption,
                // or assume existing stacks are mergeable with the crafted result.
                if (empty < required)
                {
                    owner.log($"Craft reservation: blocked before native craft; regular free={empty}, required={required}.");
                    owner.ShowNoRoom(__0);
                    return false;
                }
                owner.log($"Craft reservation: preflight passed; regular free={empty}, required={required}.");
                BeginCraft(null, out __state);
                return true;
            }
            catch (Exception e)
            {
                owner.UnknownCraft(e.GetType().Name + ": " + e.Message);
                return true;
            }
        }

        private void ShowNoRoom(Player player)
        {
            // Call the vanilla message API reflectively: publicized references
            // do not guarantee runtime accessibility or optional parameters.
            try
            {
                for (Type t = player.GetType(); t != null; t = t.BaseType)
                {
                    var method = t.GetMethods(Flags | BindingFlags.DeclaredOnly).FirstOrDefault(m =>
                    {
                        var p = m.GetParameters();
                        return m.Name == "Message" && !m.IsStatic && p.Length >= 2 &&
                            p[0].ParameterType.IsEnum && p[0].ParameterType.Name == "MessageType" &&
                            p[1].ParameterType == typeof(string) && DragCallbackSignature.OptionalTail(p,2);
                    });
                    if (method == null) continue;
                    var parameters = method.GetParameters();
                    var args = new object[parameters.Length];
                    args[0] = Enum.Parse(parameters[0].ParameterType, "Center");
                    args[1] = "$msg_noroom";
                    for (int i=2; i<args.Length; i++) args[i] = parameters[i].DefaultValue;
                    method.Invoke(player,args);
                    return;
                }
            }
            catch (Exception e) { warn("Craft reservation: could not show no-room message: " + e.Message); }
        }

        private static void ExitCraft(CraftScope __state)
        {
            if (!__state.Entered) return;
            if (craftDepth > 0) craftDepth--;
            upgradeContext = __state.PreviousUpgrade;
        }

        private static bool IsGrave(Container container)
            => container != null && container.GetComponentInParent<TombStone>() != null;

        private static void BeginTransfer(PickupReservation owner, bool grave, string origin, out TransferScope state,bool explicitDrop=false,bool batch=false)
        {
            state = TransferScope.None;
            if (grave)
            {
                if (graveDepth == 0) owner.log("Grave reservation: " + origin + "; native capacity preserved.");
                graveDepth++;
                state = TransferScope.Grave;
            }
            else
            {
                if (!owner.loggedChestScope)
                {
                    owner.loggedChestScope = true;
                    owner.log("Chest reservation: ordinary container UI transfer scope active.");
                }
                chestDepth++;
                if(explicitDrop) explicitChestDepth++;
                if(batch) batchChestDepth++;
                state = batch?TransferScope.BatchChest:explicitDrop?TransferScope.ExplicitChest:TransferScope.Chest;
            }
        }

        private static void EnterContainerBatch(Container container, Player player, string origin, out TransferScope state)
        {
            state = TransferScope.None;
            var owner = current;
            if (owner == null || !owner.plugin.AnyReservationEnabled || player == null ||
                !ReferenceEquals(player, Player.m_localPlayer)) return;
            try
            {
                if (container==null) return;
                var source = container.GetInventory();
                var personal = player.GetInventory();
                if (source == null || personal == null || ReferenceEquals(source, personal)) return;
                bool grave=IsGrave(container);
                if(!grave && batchChestDepth==0) owner.log("Take All reservation: ordinary container "+origin+" scope active.");
                BeginTransfer(owner, grave, origin, out state,batch:true);
            }
            catch (Exception e) { owner.warn("Take All reservation context unavailable; native transfer preserved: " + e); }
        }

        private static void EnterContainerTakeAll(Container __instance, Humanoid __0, out TransferScope __state)
            => EnterContainerBatch(__instance, __0 as Player, "world Take All", out __state);

        private static void EnterContainerResponse(Container __instance, bool __1, out TransferScope __state)
        {
            __state = TransferScope.None;
            if (__1) EnterContainerBatch(__instance, Player.m_localPlayer, "granted Take All response", out __state);
        }

        private static void EnterTakeAll(InventoryGui __instance, out TransferScope __state)
        {
            __state = TransferScope.None;
            var owner = current;
            var player = Player.m_localPlayer;
            if (owner == null || !owner.plugin.AnyReservationEnabled || player == null) return;
            try
            {
                var container = EquipmentPreview.Read(__instance, "m_currentContainer") as Container;
                if (container == null) return;
                var source = container.GetInventory();
                var personal = player.GetInventory();
                if (source == null || personal == null || ReferenceEquals(source, personal)) return;
                bool grave = IsGrave(container);
                if (!grave) owner.log("Take All reservation: ordinary container scope active.");
                BeginTransfer(owner, grave, "inventory Take All", out __state,batch:true);
            }
            catch (Exception e)
            {
                owner.warn("Take All reservation context unavailable; native transfer preserved: " + e);
            }
        }

        private static void EnterChest(InventoryGui __instance, object[] __args, out TransferScope __state)
        {
            __state = TransferScope.None;
            var owner = current;
            var player = Player.m_localPlayer;
            if (owner == null || !owner.plugin.AnyReservationEnabled || player == null ||
                __args == null || __args.Length == 0 || !(__args[0] is InventoryGrid grid)) return;
            try
            {
                var container = EquipmentPreview.Read(__instance, "m_currentContainer") as Container;
                if (container == null) return;
                var source = container.GetInventory();
                var target = EquipmentPreview.Read(grid, "m_inventory") as Inventory;
                var personal = player.GetInventory();
                if (source == null || target == null || personal == null || ReferenceEquals(source, personal)) return;
                var visual = EquipmentPreview.Read(__instance, "m_dragGo") as UnityEngine.Object;
                var dragSource = EquipmentPreview.Read(__instance, "m_dragInventory") as Inventory;
                bool dragging = visual != null;
                if (!ReservationPolicy.IsIncomingContainerTransfer(dragging, ReferenceEquals(target, source),
                    ReferenceEquals(target, personal), ReferenceEquals(dragSource, source))) return;
                BeginTransfer(owner, IsGrave(container), "individual UI transfer", out __state,explicitDrop:dragging && ReferenceEquals(target,personal));
            }
            catch (Exception e)
            {
                owner.warn("Chest reservation context unavailable; native transfer preserved: " + e);
            }
        }

        private static void ExitTransfer(TransferScope __state)
        {
            if (__state == TransferScope.Grave && graveDepth > 0) graveDepth--;
            if ((__state == TransferScope.Chest || __state == TransferScope.ExplicitChest || __state == TransferScope.BatchChest) && chestDepth > 0) chestDepth--;
            if (__state == TransferScope.ExplicitChest && explicitChestDepth > 0) explicitChestDepth--;
            if (__state == TransferScope.BatchChest && batchChestDepth > 0) batchChestDepth--;
        }

        private static void EnterPickup(Humanoid __instance, out bool __state)
        {
            var owner = current;
            __state = owner != null && owner.plugin.AnyReservationEnabled && ReferenceEquals(__instance, Player.m_localPlayer);
            if (__state) depth++;
        }

        private static void ExitPickup(bool __state)
        { if (__state && depth > 0) depth--; }

        private bool[] PlacementMask(Inventory inv,int w,int h)
            => ReservationPolicy.ReservedCells(w,h,plugin.ReservationEnabled,
                explicitChestDepth>0 && graveDepth==0?null:plugin.ReservedLockCells(inv));

        private static bool Snapshot(Inventory inv, out bool[] occupied, out bool[] reserved, out int w, out int h, bool includeCraft = false)
        {
            occupied = null; reserved=null; w = 0; h = 0;
            var owner = current;
            var player = Player.m_localPlayer;
            if (owner == null || player == null ||
                !owner.plugin.AnyReservationEnabled || !ReservationPolicy.ScopeActive(depth > 0, chestDepth > 0,
                    craftDepth > 0, graveDepth > 0, includeCraft) ||
                !ReferenceEquals(inv, player.GetInventory())) return false;
            if(!ReadGrid(inv,out occupied,out w,out h)) return false;
            reserved=owner.PlacementMask(inv,w,h);
            return reserved.Any(v=>v);
        }

        private static bool ReadGrid(Inventory inv, out bool[] occupied, out int w, out int h)
        {
            occupied = null;
            w = inv.GetWidth(); h = inv.GetHeight();
            if (w < 2 || h < 3 || w > 32 || h > 32 || w * h - SlotLayout.EquipmentCount < w) return false;
            occupied = new bool[w*h];
            foreach (var item in inv.GetAllItems())
            {
                if (item == null) return false;
                var pos = item.m_gridPos;
                if (pos.x < 0 || pos.x >= w || pos.y < 0 || pos.y >= h) return false;
                int index = pos.y * w + pos.x;
                if (occupied[index]) return false;
                occupied[index] = true;
            }
            return true;
        }

        private static void FindPostfix(Inventory __instance, bool __0, ref Vector2i __result)
        {
            if (!Snapshot(__instance, out var occupied, out var reserved, out int w, out int h, includeCraft: true)) return;
            if (__result.x < 0 || __result.y < 0 || __result.x >= w || __result.y >= h) return;
            int index = __result.y * w + __result.x;
            if (!reserved[index]) return;
            if (graveDepth > 0)
            {
                // A tombstone is recovery, not an ordinary loot container.
                // Keep the native valid reserved slot if no usual cell is free.
                int target = ReservationPolicy.RedirectPlacement(occupied,reserved,w,h,__0,index,true);
                if (target != index) __result = new Vector2i(target%w,target/w);
                return;
            }
            // Do not change successful ordinary placements, invent a slot when
            // vanilla found none, or affect an overlapping pickup/chest transfer.
            var upgrade = upgradeContext;
            bool upgrading = craftDepth > 0 && depth == 0 && chestDepth == 0 && upgrade != null &&
                upgrade.Width == w && upgrade.Height == h;
            int next = ReservationPolicy.RedirectPlacement(occupied,reserved,w,h,__0,index,false,
                upgrading?upgrade.PreferredCell:-1);
            // Once native crafting has begun, do not introduce a new failure
            // after materials may have been consumed. If another patch or an
            // unexpected output count used the reserved free space, keep vanilla's
            // result rather than risk destroying or dropping a crafted item.
            if (next < 0 && craftDepth > 0 && depth == 0 && chestDepth == 0)
            {
                if (!current.loggedCraftFallback)
                {
                    current.loggedCraftFallback = true;
                    current.warn("Craft reservation: native fallback preserved to protect crafted or upgraded output.");
                }
                return;
            }
            __result = next < 0 ? new Vector2i(-1,-1) : new Vector2i(next%w,next/w);
        }

        private static bool BlockBatchPosition(Inventory inv,int x,int y)
        {
            if(batchChestDepth<=0 || graveDepth>0 || explicitChestDepth>0 ||
                !Snapshot(inv,out var occupied,out var reserved,out int w,out int h) ||
                x<0 || y<0 || x>=w || y>=h) return false;
            if(!ReservationPolicy.BlockBatchPosition(true,false,false,occupied,reserved,y*w+x)) return false;
            if(!current.loggedBatchPosition)
            {
                current.loggedBatchPosition=true;
                current.log($"Take All reservation: skipped positional transfer to reserved empty cell ({x+1},{y+1}); native retry.");
            }
            return true;
        }

        private static bool BatchAddPositionPrefix(Inventory __instance,int __2,int __3,ref bool __result)
        {
            if(!BlockBatchPosition(__instance,__2,__3)) return true;
            __result=false; return false;
        }
        private static bool BatchAddVectorPrefix(Inventory __instance,Vector2i __1,ref bool __result)
        {
            if(!BlockBatchPosition(__instance,__1.x,__1.y)) return true;
            __result=false; return false;
        }
        private static bool BatchMovePositionPrefix(Inventory __instance,int __3,int __4,ref bool __result)
        {
            if(!BlockBatchPosition(__instance,__3,__4)) return true;
            __result=false; return false;
        }

        private static void EmptyPostfix(Inventory __instance, ref int __result)
        { if (Snapshot(__instance,out var occupied,out var reserved,out int w,out int h)) __result = ReservationPolicy.CountAvailable(occupied,reserved); }

        private static void HavePostfix(Inventory __instance, ref bool __result)
        { if (Snapshot(__instance,out var occupied,out var reserved,out int w,out int h)) __result = ReservationPolicy.CountAvailable(occupied,reserved) > 0; }

        private static bool CanFit(Inventory inv, ItemDrop.ItemData item, int count)
        {
            if (item == null || item.m_shared == null || !Snapshot(inv,out var occupied,out var reserved,out int w,out int h)) return true;
            if (count <= 0) count = item.m_stack;
            int maxStack = item.m_shared.m_maxStackSize;
            int empty = ReservationPolicy.CountAvailable(occupied,reserved);
            if (ReservationPolicy.Fits(count,maxStack,empty,0)) return true;
            long stackSpace = 0;
            // Conservative: only count matching item identity fields and known
            // world level. Vanilla still decides whether merging is legal.
            if (maxStack > 1 && worldLevel != null)
            {
                var level = worldLevel.GetValue(item);
                foreach (var existing in inv.GetAllItems())
                {
                    if (existing == null || existing.m_shared == null || ReferenceEquals(existing,item)) continue;
                    if (existing.m_shared.m_name != item.m_shared.m_name ||
                        existing.m_quality != item.m_quality ||
                        !Equals(worldLevel.GetValue(existing),level)) continue;
                    stackSpace += Math.Max(0,existing.m_shared.m_maxStackSize-existing.m_stack);
                }
            }
            bool fits = ReservationPolicy.Fits(count,maxStack,empty,stackSpace);
            if (!fits && !current.loggedBlocked)
            {
                current.loggedBlocked = true;
                current.log((chestDepth > 0 ? "Chest reservation" : "Pickup reservation") + ": available inventory cells full; enabled equipment/manual reservations excluded.");
            }
            if (fits) current.loggedBlocked = false;
            return fits;
        }
        private static void CanPostfix(Inventory __instance, ItemDrop.ItemData __0, int __1, ref bool __result)
        { if (__result && !CanFit(__instance,__0,__1)) __result = false; }

        // Guard direct pickup additions before they can partially mutate an item
        // stack; do not override a successful vanilla capacity check globally.
        private static bool AddPrefix(Inventory __instance, ItemDrop.ItemData __0, ref bool __result)
        {
            if (CanFit(__instance,__0,__0 == null ? 0 : __0.m_stack)) return true;
            __result = false;
            return false;
        }

        public void Dispose()
        {
            if (current == this) current = null;
            harmony?.UnpatchSelf();
            harmony = null;
        }
    }
}
