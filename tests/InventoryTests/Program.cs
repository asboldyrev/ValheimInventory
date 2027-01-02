using System.Linq;
using System;
using System.Collections.Generic;
using ValheimInventory;

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
foreach (int rows in new[] { 4, 5, 6, 9 })
{
    var layout = new SlotLayout(8, rows);
    Check(layout.Capacity == 8 * rows, "Capacity");
    Check(layout.RegularCapacity == 8 * rows - 6, "Regular capacity");
    int count = 0;
    for (int y = 0; y < rows; y++)
        for (int x = 0; x < 8; x++)
            if (layout.IsEquipmentCell(x, y)) count++;
    Check(count == 6, "Exactly six equipment cells");
    for (int i = 0; i < SlotLayout.EquipmentCount; i++)
    {
        layout.EquipmentCell(i, out int x, out int y);
        Check(x == i + 2 && y == rows - 1, "Equipment coordinates");
        Check(layout.IsEquipmentCell(x, y), "Equipment classification");
    }
    Check(!layout.Contains(-1, 0) && !layout.Contains(8, 0) && !layout.Contains(0, rows), "Bounds");
    Check(!layout.IsEquipmentCell(0, rows), "Out of bounds");
}
try { _ = new SlotLayout(0, 4); throw new Exception("Invalid dimensions accepted"); }
catch (ArgumentOutOfRangeException) { }
try { _ = new SlotLayout(1, 1); throw new Exception("Small layout accepted"); }
catch (ArgumentException) { }
Console.WriteLine("Inventory layout tests passed.");

foreach (int rows in new[] { 4, 6, 9 })
{
    int capacity = rows * 8, start = capacity - 6;
    var random = new Random(rows);
    for (int trial = 0; trial < 400; trial++)
    {
        int count = random.Next(6, capacity + 1);
        int[] kinds = Enumerable.Range(0, count).Select(i => i < 6 ? i : -1).ToArray();
        int[] input = Enumerable.Range(0, capacity).Select(i => i < count ? i : -1).OrderBy(_ => random.Next()).ToArray();
        var output = EquipmentOrder.Arrange(input, kinds, 8);
        Check(output.Where(i => i >= 0).OrderBy(i => i).SequenceEqual(Enumerable.Range(0, count)), "No items lost or duplicated");
        for (int i = 0; i < 6; i++) Check(output[start + i] == i, "Correct worn slot");
        Check(output.SequenceEqual(EquipmentOrder.Arrange(output, kinds, 8)), "Stable arrangement");
    }
    int[] full = Enumerable.Range(0, capacity).ToArray();
    int[] allOrdinary = Enumerable.Repeat(-1, capacity).ToArray();
    Check(full.SequenceEqual(EquipmentOrder.Arrange(full, allOrdinary, 8)), "Full overflow preserved");
    int[] partial = Enumerable.Repeat(-1, capacity).ToArray();
    partial[start] = 0;
    var moved = EquipmentOrder.Arrange(partial, new[] {-1}, 8);
    Check(moved[8] == 0 && moved[start] == -1, "Unequipped item moved out");
}
Console.WriteLine("Equipment order tests passed.");

var privateChanged = new PrivateChanged();
var notifier = NativeInventoryChanged.Resolve(typeof(PrivateChanged));
Check(notifier != null, "Private optional Changed resolved");
notifier.Notify(privateChanged);
Check(privateChanged.Calls == 1 && privateChanged.First && !privateChanged.Second, "Native defaults forwarded");
notifier.Notify(privateChanged);
Check(privateChanged.Calls == 2, "Repeated private invocation");
var legacy = new LegacyChanged();
NativeInventoryChanged.Resolve(typeof(LegacyChanged)).Notify(legacy);
Check(legacy.Calls == 1, "Legacy zero-argument invocation");
Check(NativeInventoryChanged.Resolve(typeof(UnknownChanged)) == null, "Unknown signature rejected");
Console.WriteLine("Native notification tests passed.");

Check(EquipmentDragRules.Decide(true,true,-1,0,0,false,true,0,true,false)==DragDecision.EquipDragged,"Replace helmet");
Check(EquipmentDragRules.Decide(true,true,-1,0,-1,false,false,-1,false,false)==DragDecision.Reject,"Reject material");
Check(EquipmentDragRules.Decide(true,true,-1,0,1,false,false,-1,false,false)==DragDecision.Reject,"Reject wrong equipment");
Check(EquipmentDragRules.Decide(true,true,0,-1,0,true,false,-1,false,false)==DragDecision.UnequipDragged,"Drag to unequip");
Check(EquipmentDragRules.Decide(true,true,0,-1,0,true,true,0,false,false)==DragDecision.EquipTarget,"Swap equip from paperdoll");
Check(EquipmentDragRules.Decide(true,true,0,-1,0,true,true,-1,false,false)==DragDecision.Reject,"Prevent swapping material into paperdoll");
Check(EquipmentDragRules.Decide(false,true,-1,0,0,false,false,-1,false,false)==DragDecision.Reject,"Container equip deferred");
Check(EquipmentDragRules.Decide(true,false,0,-1,0,true,false,-1,false,false)==DragDecision.Native,"Native transfer to empty chest");
Check(EquipmentDragRules.Decide(true,true,0,0,0,true,true,0,true,true)==DragDecision.Native,"Cancel same-cell drag");
Console.WriteLine("Equipment drag decision tests passed.");

var api = new MockInventoryGui();
var selected = typeof(MockInventoryGui).GetMethod("OnSelectedItem");
var released = typeof(MockInventoryGui).GetMethod("OnReleasedItem");
var oldSelected = typeof(MockInventoryGui).GetMethod("LegacySelected");
var rightClick = typeof(MockInventoryGui).GetMethod("OnRightClickItem");
var oldRightClick = typeof(MockInventoryGui).GetMethod("LegacyRightClick");
var gridType = typeof(MockGrid);
var itemType = typeof(MockItem);
var posType = typeof(MockPosition);
Check(DragCallbackSignature.PositionIndex(selected.GetParameters(), gridType, itemType, posType) == 2, "Valheim 1.0.32 selected signature");
Check(DragCallbackSignature.PositionIndex(released.GetParameters(), gridType, itemType, posType) == 2, "Valheim 1.0.32 release signature");
Check(DragCallbackSignature.PositionIndex(oldSelected.GetParameters(), gridType, itemType, posType) == 1, "Legacy selected signature");
Check(DragCallbackSignature.RightClickArity(rightClick.GetParameters(), gridType, itemType, posType) == 3, "Valheim 1.0.32 right-click signature");
var mockGrid = new MockGrid();
var mockItem = new MockItem();
var mockPos = new MockPosition { X = 6, Y = 4 };
rightClick.Invoke(api, DragCallbackSignature.RightClickArguments(rightClick, posType, mockGrid, mockItem, mockPos));
Check(api.Grid == mockGrid && api.Item == mockItem && api.Position.X == 6 && api.Position.Y == 4, "Forward actual item position");
Check(DragCallbackSignature.RightClickArity(oldRightClick.GetParameters(), gridType, itemType, posType) == 2, "Legacy right-click signature");
oldRightClick.Invoke(api, DragCallbackSignature.RightClickArguments(oldRightClick, posType, mockGrid, mockItem, mockPos));
Check(api.Grid == mockGrid && api.Item == mockItem && api.Position.X == -1, "Legacy invocation");
Console.WriteLine("Drag callback signature tests passed.");

foreach (int rows in new[] {4,6,9})
{
    int capacity = rows * 8;
    var grid = new bool[capacity];
    Check(ReservationPolicy.CountFree(grid,8,rows)==capacity-6,"Reserve exactly six cells");
    Check(ReservationPolicy.FindFree(grid,8,rows,true)==0,"Top-first preference");
    Check(ReservationPolicy.FindFree(grid,8,rows,false)==capacity-8,"Bottom-first retains two regular cells");
    for(int i=0;i<capacity-6;i++) grid[i]=true;
    Check(ReservationPolicy.CountFree(grid,8,rows)==0,"Reserved empty cells ignored");
    Check(ReservationPolicy.FindFree(grid,8,rows,true)==-1 && ReservationPolicy.FindFree(grid,8,rows,false)==-1,"No reserved fallback");
    grid[capacity-7]=false;
    Check(ReservationPolicy.FindFree(grid,8,rows,false)==capacity-7,"Last ordinary cell usable");
}
Check(!ReservationPolicy.Fits(1,50,0,0),"Reject when only reserved cells are empty");
Check(ReservationPolicy.Fits(12,50,0,12),"Existing stack still usable");
Check(!ReservationPolicy.Fits(13,50,0,12),"No partial stack overflow");
Check(ReservationPolicy.Fits(60,50,1,10),"Combine ordinary cell and existing stack");
Console.WriteLine("Pickup reservation tests passed.");

Check(ReservationPolicy.IsIncomingContainerTransfer(false,true,false,false),"Scope chest selection / quick transfer");
Check(ReservationPolicy.IsIncomingContainerTransfer(true,false,true,true),"Scope chest-to-player drag");
Check(!ReservationPolicy.IsIncomingContainerTransfer(true,true,false,false),"Do not scope player-to-chest drag");
Check(!ReservationPolicy.IsIncomingContainerTransfer(true,false,true,false),"Do not scope player rearrangement");
Check(!ReservationPolicy.IsIncomingContainerTransfer(false,false,true,false),"Do not scope player selection");
Console.WriteLine("Chest transfer scope tests passed.");

Check(ReservationPolicy.Migrate(true,true),"Both enabled remain enabled");
Check(!ReservationPolicy.Migrate(true,false),"Respect old chest opt-out");
Check(!ReservationPolicy.Migrate(false,true),"Respect old pickup opt-out");
Check(!ReservationPolicy.Migrate(false,false),"Both disabled remain disabled");
Console.WriteLine("Unified reservation migration tests passed.");

Check(ReservationPolicy.RequiredCraftCells(1,1,1)==1,"New equipment requires one regular cell");
Check(ReservationPolicy.RequiredCraftCells(20,1,100)==1,"Craft stack requires one cell");
Check(ReservationPolicy.RequiredCraftCells(20,6,100)==2,"Batch craft rounds up");
Check(ReservationPolicy.RequiredCraftCells(1,4,1)==4,"Batch unstackable items");
Check(ReservationPolicy.RequiredCraftCells(0,1,50)==-1,"Reject invalid recipe amount");
Check(ReservationPolicy.RequiredCraftCells(1,0,50)==-1,"Reject invalid batch amount");
Check(ReservationPolicy.RequiredCraftCells(1,1,0)==-1,"Reject invalid max stack");
Check(ReservationPolicy.RequiredCraftCells(int.MaxValue,int.MaxValue,1)==int.MaxValue,"Capacity arithmetic saturates");
Console.WriteLine("New craft capacity tests passed.");

foreach (int rows in new[] {4,6,9})
{
    int capacity = rows * 8, first = capacity - SlotLayout.EquipmentCount;
    var grid = Enumerable.Repeat(true, capacity).ToArray();
    // Inventory was full when upgrading started. Native removes the old item.
    int ordinary = ReservationPolicy.PreferredUpgradeCell(8,rows,4,1,-1);
    Check(ordinary == 12, "Unworn ordinary upgrade origin");
    grid[ordinary] = false;
    grid[first] = false;
    Check(ReservationPolicy.FindUpgradePlacement(grid,8,rows,false,ordinary)==ordinary,"Reuse freed ordinary origin");
    grid[ordinary] = true;
    Check(ReservationPolicy.FindUpgradePlacement(grid,8,rows,false,ordinary)==-1,"Occupied origin cannot be reused");
    int worn = ReservationPolicy.PreferredUpgradeCell(8,rows,first%8,first/8,0);
    Check(worn == first, "Matching worn origin eligible");
    Check(ReservationPolicy.FindUpgradePlacement(grid,8,rows,false,worn)==first,"Reuse freed worn origin with ordinary cells full");
    Check(ReservationPolicy.PreferredUpgradeCell(8,rows,first%8,first/8,-1)==-1,"Unworn overflow is not an allowed reserved origin");
    Check(ReservationPolicy.PreferredUpgradeCell(8,rows,first%8,first/8,1)==-1,"Wrong equipment cell is not an allowed reserved origin");
    Check(ReservationPolicy.PreferredUpgradeCell(8,rows,8,rows,0)==-1,"Invalid origin ignored");
    grid[first] = true;
    grid[0] = false;
    Check(ReservationPolicy.FindUpgradePlacement(grid,8,rows,false,worn)==0,"Occupied worn origin falls back to ordinary space");
    grid[0] = true;
    grid[first+1] = false;
    Check(ReservationPolicy.FindUpgradePlacement(grid,8,rows,true,worn)==-1,"No eligible cell: retain native placement rather than reject output");
}
Console.WriteLine("Upgrade placement tests passed.");

Check(!ReservationPolicy.ScopeActive(false,false,false,false,true),"No unrelated placement scope");
Check(ReservationPolicy.ScopeActive(true,false,false,false,false),"Pickup capacity still restricted");
Check(ReservationPolicy.ScopeActive(false,true,false,false,false),"Chest capacity still restricted");
Check(!ReservationPolicy.ScopeActive(false,false,true,false,false),"Craft capacity remains native");
Check(ReservationPolicy.ScopeActive(false,false,true,false,true),"Craft placement remains reserved");
Check(!ReservationPolicy.ScopeActive(false,false,false,true,false),"Grave capacity remains native");
Check(!ReservationPolicy.ScopeActive(true,true,true,true,false),"Grave overrides nested strict capacity");
Check(ReservationPolicy.ScopeActive(false,false,false,true,true),"Grave placement preference active");
foreach (int rows in new[] {4,6,9})
{
    int capacity = rows * 8, first = capacity - SlotLayout.EquipmentCount;
    var grid = new bool[capacity];
    Check(ReservationPolicy.FindGravePlacement(grid,8,rows,true,-1)==-1,"Do not override native failure");
    Check(ReservationPolicy.FindGravePlacement(grid,8,rows,true,capacity)==capacity,"Ignore invalid native position");
    Check(ReservationPolicy.FindGravePlacement(grid,8,rows,true,10)==10,"Preserve native ordinary position");
    for (int i=0; i<first; i++) grid[i] = true;
    grid[first-1] = false;
    int position = ReservationPolicy.FindGravePlacement(grid,8,rows,false,first);
    Check(position==first-1,"Prefer last free ordinary cell");
    grid[position] = true;
    // Simulate recovery of the rest of a completely filled pre-death bag.
    // Every actual empty cell remains usable; nothing is blocked by reservation.
    for (int i=first; i<capacity; i++)
    {
        position = ReservationPolicy.FindGravePlacement(grid,8,rows,true,i);
        Check(position==i && !grid[position],"Preserve native reserved slot when regular cells full");
        grid[position] = true;
    }
    Check(grid.All(v=>v),"Recover up to actual inventory capacity");
    Check(ReservationPolicy.FindGravePlacement(grid,8,rows,true,-1)==-1,"Full native inventory remains full");
}
Console.WriteLine("Grave recovery preference and capacity tests passed.");

Check(QuickSlotBinding.Count(-1)==0 && QuickSlotBinding.Count(0)==0 && QuickSlotBinding.Count(3)==3 &&
    QuickSlotBinding.Count(8)==8 && QuickSlotBinding.Count(99)==8,"Virtual slot count bounds");
foreach (int rows in new[] {4,6,9})
{
    for (int y=0;y<rows;y++)
    for (int x=0;x<8;x++)
    {
        bool ordinary = y*8+x < rows*8-SlotLayout.EquipmentCount;
        var binding=QuickSlotBinding.Encode(x,y);
        Check(QuickSlotBinding.TryResolve(binding,8,rows,out int bx,out int by)==ordinary,"Only ordinary cells bind");
        Check(bx==x && by==y,"Coordinates round-trip");
    }
}
Check(!QuickSlotBinding.TryResolve("",8,4,out _,out _),"Empty binding");
Check(!QuickSlotBinding.TryResolve("1,2,3",8,4,out _,out _),"Malformed binding");
Check(!QuickSlotBinding.TryResolve("abc,1",8,4,out _,out _),"Non-numeric binding");
Check(!QuickSlotBinding.TryResolve("-1,2",8,4,out _,out _),"Negative coordinate");
Check(!QuickSlotBinding.TryResolve("8,1",8,4,out _,out _),"Column beyond inventory");
Check(!QuickSlotBinding.TryResolve("7,9",8,4,out _,out _),"Row beyond inventory");
Check(QuickSlotBinding.TryResolve("7,3",8,5,out _,out _),"Binding valid with purchased row");
Check(!QuickSlotBinding.TryResolve("7,3",8,4,out _,out _),"Binding disabled when row becomes equipment");
Check(!QuickSlotBinding.TryResolve("2147483648,0",8,4,out _,out _),"Integer overflow rejected");
// Binding remains a coordinate, regardless of which item occupies that cell.
var items = new string[32];
string shortcut=QuickSlotBinding.Encode(2,1);
items[10]="first";
Check(QuickSlotBinding.TryResolve(shortcut,8,4,out int cx,out int cy) && items[cy*8+cx]=="first","Resolve current cell content");
items[10]="replacement";
Check(QuickSlotBinding.TryResolve(shortcut,8,4,out cx,out cy) && items[cy*8+cx]=="replacement","Replacement follows cell not item");
items[10]=null;
Check(QuickSlotBinding.TryResolve(shortcut,8,4,out cx,out cy) && items[cy*8+cx]==null,"Empty cell retains binding");
Console.WriteLine("Virtual quick-slot binding tests passed.");

Check(QuickSlotLayout.RowWidth(0,70f,80f)==0f,"No quick-slot area when disabled");
Check(QuickSlotLayout.RowWidth(1,70f,80f)==70f,"One slot has no trailing gap");
Check(QuickSlotLayout.RowWidth(3,70f,80f)==230f,"Three slots use actual content width");
Check(QuickSlotLayout.PanelWidth(1,70f,80f,8f)==218f,"Inventory panel retains room for compact instructions");
for (int count=1;count<=8;count++)
{
    float size=69f,step=75f,padding=9f;
    float width=QuickSlotLayout.RowWidth(count,size,step);
    Check(QuickSlotLayout.PanelWidth(count,size,step,padding)>=width+2*padding,"Background encloses all slots");
    float lower=-52f,gap=10f,top=QuickSlotLayout.Below(lower,gap);
    Check(top<lower && lower-top==gap,"Top strip is entirely below native hotbar");
    float right=140f,center=-290f;
    float left=QuickSlotLayout.Beside(right,gap), besideTop=QuickSlotLayout.CenteredTop(center,size);
    Check(left>=right+gap && besideTop-size*.5f==center,"Bottom strip clears adjacent power and aligns centers");
    float available=width*.8f,scale=QuickSlotLayout.FitScale(width,available);
    Check(Math.Abs(scale-.8f)<.0001f && QuickSlotLayout.RowWidth(count,size*scale,step*scale)<=available+.0001f,
        "Scale row to fit available HUD width");
}
Check(QuickSlotLayout.FitScale(80f,100f)==1f && QuickSlotLayout.FitScale(80f,-10f)==0f,"Never enlarge or choose negative fit scale");
Check(QuickSlotLayout.StackLabel(1,10,true)=="1/10","Single remaining potion count visible");
Check(QuickSlotLayout.StackLabel(7,10,false)=="7","Native current-only amount");
Check(QuickSlotLayout.StackLabel(100,100,true)=="100/100","Full stack amount");
Check(QuickSlotLayout.StackLabel(4,10,true,true)=="4 / 10","Gameplay HUD stack spacing");
Check(QuickSlotLayout.StackLabel(4,10,false,true)=="4","Current-only HUD amounts remain supported");
Check(!QuickSlotLayout.IsNeutralHudTint(1,1,1,1),"Opaque white sample is not a neutral tile");
Check(!QuickSlotLayout.IsNeutralHudTint(.25f,.53f,.72f,.62f),"Equipped sample is not a neutral tile");
var whiteHud=QuickSlotLayout.HudTileTint(1,1,1,1,false);
Check(whiteHud.R<.3f && whiteHud.G<.3f && whiteHud.B<.3f && whiteHud.A<.7f && whiteHud.A>.2f,"White source falls back to dark translucent background");
var neutralHud=QuickSlotLayout.HudTileTint(.2f,.15f,.1f,.4f,false);
Check(neutralHud.R==.2f && neutralHud.G==.15f && neutralHud.B==.1f && neutralHud.A==.4f,"Preserve a valid dark neutral source");
var opaqueHud=QuickSlotLayout.HudTileTint(.2f,.15f,.1f,1f,false);
Check(opaqueHud.A<.7f,"Opaque neutral source is made translucent");
var equippedHud=QuickSlotLayout.HudTileTint(1,1,1,1,true);
Check(equippedHud.B>equippedHud.R && equippedHud.A<1f,"Equipped item has independent blue tint");
var unequippedHud=QuickSlotLayout.HudTileTint(equippedHud.R,equippedHud.G,equippedHud.B,equippedHud.A,false);
Check(unequippedHud.R==whiteHud.R && unequippedHud.A==whiteHud.A,"Equipment tint never leaks into neutral slots");
Check(QuickSlotLayout.StackLabel(0,10,true)=="" && QuickSlotLayout.StackLabel(1,1,true)=="","No amount for empty cell or nonstackable tool");
foreach (int count in Enumerable.Range(0,9))
foreach (var preference in new[]{QuickSlotHudRows.One,QuickSlotHudRows.Two})
{
    int columns=QuickSlotLayout.HudColumns(count,preference), rows=QuickSlotLayout.RowCount(count,columns);
    int expected=count==0?0:preference==QuickSlotHudRows.Two && count>1?2:1;
    Check(rows==expected,"HUD row setting independent of active count except zero/one");
    if (count==0) { Check(columns==0 && QuickSlotLayout.StripHeight(rows,70,75)==0,"Disabled HUD has no geometry"); continue; }
    Check(columns==(preference==QuickSlotHudRows.Two?(count+1)/2:count),"Balanced columns");
    float height=QuickSlotLayout.StripHeight(rows,70,75);
    float top=QuickSlotLayout.BottomTop(-290,70,75,rows);
    Check(height==70+(rows-1)*75 && top-(rows-1)*75==QuickSlotLayout.CenteredTop(-290,70),
        "Additional bottom HUD row grows up without moving bottom row");
    Check(QuickSlotLayout.RowWidth(columns,70,75)<=QuickSlotLayout.RowWidth(count,70,75),"Width fits the longest row only");
    for(int i=0;i<count;i++) Check(i%columns<columns && i/columns<rows,"Stable left-to-right slot order");
}
Check(QuickSlotLayout.HudColumns(8,QuickSlotHudRows.Two)==4,"Maximum slots are 4+4");
Check(QuickSlotLayout.HudColumns(5,QuickSlotHudRows.Two)==3,"Odd counts are balanced 3+2");
Check(!QuickSlotLayout.ShowDurability(true,1f),"Fully repaired tool hides the track");
Check(!QuickSlotLayout.ShowDurability(true,1.001f),"Over-full durability hides the track");
Check(QuickSlotLayout.ShowDurability(true,.999f),"Minor wear shows durability");
Check(QuickSlotLayout.ShowDurability(true,0f),"Broken tool shows empty track");
Check(!QuickSlotLayout.ShowDurability(false,.5f) && !QuickSlotLayout.ShowDurability(true,float.NaN),"No invalid or non-durable track");
var dockScreen=new QuickSlotLayout.DockBounds(0,0,1920,1080);
var dockFood=new QuickSlotLayout.DockBounds(20,16,84,216);
var dockMeters=new QuickSlotLayout.DockBounds(620,16,1300,140);
const float dockSize=55,dockStep=60,dockGap=8;
for(int n=1;n<=8;n++)
foreach(var pref in new[]{QuickSlotHudRows.One,QuickSlotHudRows.Two})
{
    int cols=QuickSlotLayout.HudColumns(n,pref), rr=QuickSlotLayout.RowCount(n,cols);
    Check(QuickSlotLayout.TryFoodDock(dockScreen,dockFood,dockMeters,cols,rr,dockSize,dockStep,dockGap,out var dock),"Food dock fits ordinary HUD");
    float height=QuickSlotLayout.StripHeight(rr,dock.Size,dock.Step);
    Check(dock.Side=="right"&&dock.X==dockFood.Right+dockGap&&dock.Y-height==dockFood.Bottom&&
        dock.Size==dockSize&&dock.Step==dockStep,"Follow food column bottom-right at original native size, grow up");
    var area=new QuickSlotLayout.DockBounds(dock.X,dock.Y-height,
        dock.X+QuickSlotLayout.RowWidth(cols,dock.Size,dock.Step),dock.Y);
    Check(dockScreen.Contains(area,0)&&!area.Overlaps(dockFood,0)&&!area.Overlaps(dockMeters,0),"Dock avoids all measured rectangles");
}
var shiftedFood=new QuickSlotLayout.DockBounds(300,120,380,368);
Check(QuickSlotLayout.TryFoodDock(dockScreen,shiftedFood,dockMeters,3,1,dockSize,dockStep,dockGap,out var shiftedDock)&&
    shiftedDock.Size==dockSize&&shiftedDock.Step==dockStep&&shiftedDock.X==380+dockGap&&shiftedDock.Y==120+dockSize,
    "Food size and position never resize quick slots");
var bottomEdgeFood=new QuickSlotLayout.DockBounds(20,4,52,104);
Check(QuickSlotLayout.TryFoodDock(dockScreen,bottomEdgeFood,dockMeters,3,2,dockSize,dockStep,dockGap,out var edgeDock)&&
    edgeDock.Side=="right"&&edgeDock.Y-QuickSlotLayout.StripHeight(2,dockSize,dockStep)==4,"Food at minimum bottom margin stays aligned");
var dockObstacle=new QuickSlotLayout.DockBounds(90,20,1800,216);
Check(QuickSlotLayout.TryFoodDock(dockScreen,dockFood,dockObstacle,4,2,dockSize,dockStep,dockGap,out var upper)&&upper.Side=="above"&&
    upper.Size==dockSize&&upper.Y-QuickSlotLayout.StripHeight(2,upper.Size,upper.Step)>dockObstacle.Top,"Fallback above avoids crowded right side without shrinking");
var smallScreen=new QuickSlotLayout.DockBounds(0,0,100,150);
Check(!QuickSlotLayout.TryFoodDock(smallScreen,new QuickSlotLayout.DockBounds(10,4,74,148),default,8,2,dockSize,dockStep,dockGap,out _),
    "Impossible full-size dock safely uses native fallback; never shrink");
Console.WriteLine("Quick-slot visual layout tests passed.");


foreach (int rows in new[] { 4, 5, 6, 9 })
foreach (int quick in new[] { 0, 1, 3, 4, 5, 8 })
{
    var window = new InventoryWindowLayout(8,rows,100,100,90,90,quick);
    Check(window.EquipmentLeft > window.GridWidth,"No overlap between ordinary or equipment cells");
    Check(window.EquipmentStep==100,"Equipment rows match native pitch");
    Check(window.BodyHeight >= window.GridHeight && window.BodyHeight >= 2*window.EquipmentStep+90,"All visible rows fit");
    Check(window.Height >= window.HeaderHeight + window.BodyHeight + window.Padding,"Ordinary grid fits");
    Check(window.ArmorWidth+window.WeightWidth+12<=window.GridWidth,"Metrics fit beside title in ordinary header");
    Check(window.HeaderHeight<100,"Compact single-row header");
    Check(window.QuickRows==(quick+3)/4,"Four virtual slots in each row");
    if (quick>0)
    {
        Check(window.QuickTop > window.HeaderHeight+window.Padding+2*window.EquipmentStep+90,"Quick slots below equipment");
        Check(window.Height >= window.QuickTop+window.QuickHeight,"Quick slots inside window");
        Check(window.SidebarWidth >= (Math.Min(4,quick)-1)*window.QuickStep+window.QuickSize,"Quick shortcuts fit sidebar");
    }
}
var compactSixRows=new InventoryWindowLayout(8,6,100,100,90,90,8);
Check(compactSixRows.BodyHeight==compactSixRows.GridHeight,"Eight shortcuts do not extend six-row inventory");
Check(compactSixRows.QuickRows==2 && compactSixRows.QuickStep==100 && compactSixRows.QuickRowStep==100 &&
    compactSixRows.QuickSize==90,"Two rows of four at native pitch");
Check(InventoryWindowLayout.WeightFraction(150,300)==.5f,"Weight meter ratio");
Check(InventoryWindowLayout.WeightFraction(350,300)==1f && InventoryWindowLayout.Overweight(350,300),"Overweight meter clamp and red state");
Check(!InventoryWindowLayout.Overweight(300,300) && !InventoryWindowLayout.Overweight(100,0),"Capacity and unknown maximum are not overload");
Check(InventoryWindowLayout.WeightFraction(0,0)==0f,"Missing capacity guard");
Console.WriteLine("Compact unified window layout tests passed.");

var chestDock=ContainerWindowLayout.Below(40,550,980,375,0,46,100);
Check(chestDock.Left==40 && chestDock.Top==550 && chestDock.Width==980 && chestDock.Height==375 &&
    chestDock.ViewportReduction==0,"Container touches bag and preserves fixed native viewport");
var clippedDock=ContainerWindowLayout.Below(40,325,980,375,0,46,100);
Check(clippedDock.Left==40 && clippedDock.Top==325 && clippedDock.Width==980 &&
    clippedDock.Height==279 && clippedDock.ViewportReduction==96,"Constrain only viewport height without changing width/scale");
var crampedDock=ContainerWindowLayout.Below(40,80,980,375,0,46,100);
Check(crampedDock.Height==0,"Fail safely when even a minimum visible area cannot fit");
// Scroll offset is deliberately not an input: viewport motion does not reflow the panel.
for(int offset=-2000;offset<=2000;offset+=100)
{
    var stable=ContainerWindowLayout.Below(40,550,980,375,0,46,100);
    Check(stable.Left==chestDock.Left && stable.Top==chestDock.Top &&
        stable.Width==chestDock.Width && stable.Height==chestDock.Height,"Dock invariant with scrolling");
}
Console.WriteLine("Fixed container docking tests passed.");

// Header, gutter and docking checks at normal and narrow UI widths.
foreach(int columns in new[]{4,6,8,10})
{
    var bag=new InventoryWindowLayout(columns,6,100,100,90,90,8);
    float main=ContainerWindowLayout.MainWidth(bag);
    Check(main==bag.GridWidth+2*bag.Padding && main<bag.Width,"Chest excludes sidebar");
    var area=ContainerWindowLayout.ArrangeGrid(40,main,bag.Padding);
    Check(area.GridLeft+area.GridWidth<area.TrackLeft && area.Left+area.Width<area.TrackLeft &&
        area.TrackLeft+area.TrackWidth<40+main,"Scrollbar gutter clears cells and viewport within main panel");
    foreach(float preferred in new[]{70f,150f,320f,1000f})
    {
        var header=ContainerWindowLayout.ArrangeHeader(bag.GridWidth,100,100,preferred,60,true,true);
        Check(header.TitleWidth>0 && header.CountX>=header.TitleWidth &&
            header.CountX+header.CountWidth<=header.WeightX+.001f,"Count and weight cannot overlap title");
        Check(header.TakeX+header.TakeWidth<=header.StackX+.001f &&
            header.StackX+header.StackWidth<=bag.GridWidth+.001f,"Buttons fit their row");
        if(!header.TwoRows) Check(header.WeightX+header.WeightWidth<=header.TakeX+.001f,"One-row actions clear weight");
        else Check(header.ActionOffset>=43 && header.Height>43,"Two-row actions reserve vertical space");
        if(preferred==1000) Check(header.TwoRows,"Very long title moves actions to second row");
    }
}
var shortHeader=ContainerWindowLayout.ArrangeHeader(790,100,100,100,60,true,true);
var longHeader=ContainerWindowLayout.ArrangeHeader(790,100,100,350,60,true,true);
Check(!shortHeader.TwoRows && longHeader.TwoRows,"Long header adapts instead of shrinking buttons");
Console.WriteLine("Container header and scroll gutter tests passed.");

float shortHeight=ContainerWindowLayout.NaturalHeight(510,shortHeader,14,100,90,4,410);
float longHeight=ContainerWindowLayout.NaturalHeight(510,longHeader,14,100,90,4,410);
Check(longHeight>=shortHeight+longHeader.ActionOffset-.001f,"Wrapped buttons do not consume native viewport height");
Check(longHeight-longHeader.Height-28-12>=410,"Four complete rows including native content padding fit without scroll");
var fullFour=ContainerWindowLayout.Below(40,900,818,longHeight,0,46,100);
Check(fullFour.Height==longHeight && fullFour.ViewportReduction==0,"Four-row container grows when canvas has room");
var clippedFour=ContainerWindowLayout.Below(40,410,818,longHeight,0,46,100);
Check(clippedFour.Height==364 && clippedFour.ViewportReduction>0,"Only limited canvas leaves overflow");
float large=ContainerWindowLayout.NaturalHeight(510,longHeader,14,100,90,12,1200);
Check(large<700 && large>=510+longHeader.ActionOffset,"Large wardrobe does not grow to all twelve rows");
Console.WriteLine("Container height tests passed.");

// Sort only existing item coordinates. Simulate a 48-cell bag with
// first row, equipment row, bound (including empty) and worn cells pinned.
var sortLayout=new SlotLayout(8,6);
var sortCells=Enumerable.Repeat(-1,sortLayout.Capacity).ToArray();
sortCells[2]=0; sortCells[9]=1; sortCells[15]=2; sortCells[22]=3; sortCells[29]=4; sortCells[31]=5; sortCells[46]=6;
var sortPinned=InventorySortOrder.ProtectedCells(sortLayout,new[]{9,10,-1,48});
sortPinned[31]=true;
var sortItems=new[]{
    new InventorySortItem("Hotbar",1,1),
    new InventorySortItem("Bound",100,2),
    new InventorySortItem("Zinc",5,0),
    new InventorySortItem("Apple",12,2),
    new InventorySortItem("Coal",6,1),
    new InventorySortItem("Held tool",20,0),
    new InventorySortItem("Armor",30,3)
};
foreach(var mode in new[]{InventorySortMode.Name,InventorySortMode.Weight,InventorySortMode.Category})
{
    Check(InventorySortOrder.TryPlan(sortCells,sortPinned,sortItems,mode,out var plan),"Valid sort plan");
    var expected=mode==InventorySortMode.Name?new[]{3,4,2}:mode==InventorySortMode.Weight?new[]{3,4,2}:new[]{2,4,3};
    Check(plan.Where((id,i)=>!sortPinned[i]&&id>=0).SequenceEqual(expected),"Sort order by requested key");
    Check(plan[8]==expected[0]&&plan[11]==expected[1]&&plan[12]==expected[2],"Compact around occupied and empty shortcut cells");
    Check(plan.Where((id,i)=>sortPinned[i]).SequenceEqual(sortCells.Where((id,i)=>sortPinned[i])),"All protected cells unchanged");
    Check(plan.Where(id=>id>=0).OrderBy(id=>id).SequenceEqual(Enumerable.Range(0,7)),"No item created, lost or duplicated");
    Check(InventorySortOrder.TryPlan(plan,sortPinned,sortItems,mode,out var again)&&again.SequenceEqual(plan),"Sort idempotent");
}
var weightKeys=(InventorySortItem[])sortItems.Clone();
weightKeys[2]=new InventorySortItem("Zinc",100,0);
Check(InventorySortOrder.TryPlan(sortCells,sortPinned,weightKeys,InventorySortMode.Weight,out var weightPlan)&&weightPlan[8]==2,"Sort by descending total stack weight, not name");
var duplicateSort=(int[])sortCells.Clone(); duplicateSort[8]=2;
Check(!InventorySortOrder.TryPlan(duplicateSort,sortPinned,sortItems,InventorySortMode.Name,out _),"Reject duplicate item IDs");
var missingSort=(int[])sortCells.Clone(); missingSort[15]=-1;
Check(!InventorySortOrder.TryPlan(missingSort,sortPinned,sortItems,InventorySortMode.Name,out _),"Reject missing item ID");
var invalidSort=(int[])sortCells.Clone(); invalidSort[8]=99;
Check(!InventorySortOrder.TryPlan(invalidSort,sortPinned,sortItems,InventorySortMode.Name,out _),"Reject out-of-range ID");
var poisonedKeys=(InventorySortItem[])sortItems.Clone(); poisonedKeys[2]=new InventorySortItem("Zinc",float.NaN,0);
Check(!InventorySortOrder.TryPlan(sortCells,sortPinned,poisonedKeys,InventorySortMode.Weight,out _),"Reject invalid weight");
foreach(int gridWidth in new[]{4,6,8,10})
{
    foreach(int gridRows in new[]{3,4,6,12})
    {
        var grid=new SlotLayout(gridWidth,gridRows);
        var pins=InventorySortOrder.ProtectedCells(grid,new[]{gridWidth+1});
        var ids=Enumerable.Range(0,grid.Capacity).ToArray();
        var random=new Random(gridWidth*100+gridRows);
        var data=ids.Select(i=>new InventorySortItem("item"+random.Next(8),random.Next(100),random.Next(4))).ToArray();
        foreach(var mode in new[]{InventorySortMode.Name,InventorySortMode.Weight,InventorySortMode.Category})
        {
            Check(InventorySortOrder.TryPlan(ids,pins,data,mode,out var full),"Full grid sorts without needing an empty cell");
            Check(full.Where((id,i)=>pins[i]).SequenceEqual(ids.Where((id,i)=>pins[i])),"Protected full-grid cells unchanged");
            Check(full.OrderBy(i=>i).SequenceEqual(ids),"Full grid has exactly the original items");
        }
    }
}
Console.WriteLine("Inventory sorting permutation tests passed.");

// Sidebar is a presentation choice, not a second inventory implementation.
// Both modes use the same main width and native grid pitch.
foreach(int cols in new[]{4,6,8,10})
foreach(int rowCount in new[]{3,4,6,9})
foreach(int countQuick in new[]{0,3,8})
{
    const float px=100, py=96, cw=90, ch=86;
    var on=new InventoryWindowLayout(cols,rowCount,px,py,cw,ch,countQuick,true);
    var off=new InventoryWindowLayout(cols,rowCount,px,py,cw,ch,countQuick,false);
    var grid=new SlotLayout(cols,rowCount);
    Check(on.RegularCapacity==grid.RegularCapacity && off.RegularCapacity==grid.Capacity,"Full native capacity with sidebar hidden");
    Check(off.Width==off.GridWidth+2*off.Padding && off.SidebarWidth==0 && off.QuickRows==0 && off.QuickHeight==0,
        "Hidden sidebar uses ordinary grid only");
    Check(off.GridWidth==on.GridWidth && off.GridHeight==on.GridHeight && off.BodyHeight==off.GridHeight,
        "Native grid geometry preserved");
    Check(ContainerWindowLayout.MainWidth(on)==off.Width && ContainerWindowLayout.MainWidth(off)==off.Width,
        "Chest width does not include sidebar or detached sort block");
    Check(on.SortX>=on.Padding+Math.Max(0,cols-6)*px && on.SortX+on.SortWidth<=on.Width-on.Padding+.001f &&
        on.SortY>=on.Padding+on.HeaderHeight+(rowCount-1)*py && on.SortY+on.SortHeight<=on.Height,
        "Inline toolbar occupies only last-row vacancy");
    Check(on.SortButtonX>=0 && on.SortButtonX+on.SortToolbarLength<=on.SortWidth+.001f,
        "All four inline icon buttons fit");
    Check(off.SortX>=off.Width && off.SortY==0 && off.SortButtonX+off.SortSize<=off.SortWidth &&
        off.SortButtonY+off.SortToolbarLength<=off.SortHeight+.001f && off.SortHeight<=off.Height,
        "Detached vertical toolbar sits outside full grid and above chest");
    var hiddenPins=InventorySortOrder.ProtectedCells(grid,new[]{cols+1},false);
    Check(hiddenPins.Take(cols).All(x=>x) && hiddenPins[cols+1] &&
        hiddenPins.Skip(grid.RegularCapacity).All(x=>!x),"Hidden sidebar makes former equipment cells sortable");
    var shownPins=InventorySortOrder.ProtectedCells(grid,new[]{cols+1},true);
    Check(shownPins.Skip(grid.RegularCapacity).All(x=>x),"Visible equipment cells stay protected");
}
Console.WriteLine("Optional sidebar and sorting toolbar tests passed.");

// Slider geometry: the endpoints have physical meaning, independent of UI
// scale. All intermediate values are monotonic, aligned and detached safely.
foreach(float uiScale in new[]{.65f,1f,1.35f,2f})
foreach(int cols in new[]{4,6,8,10})
foreach(int rowCount in new[]{3,4,6,9})
{
    float px=100*uiScale, py=96*uiScale, cw=90*uiScale, ch=86*uiScale;
    const float tolerance=.002f;
    var smallest=new InventoryWindowLayout(cols,rowCount,px,py,cw,ch,8,true,0);
    var largest=new InventoryWindowLayout(cols,rowCount,px,py,cw,ch,8,true,100);
    float maxSize=Math.Min(px*.72f,ch*.70f);
    Check(Math.Abs(3*smallest.SortSize+2*smallest.SortGap-cw)<tolerance,
        "Minimum preserves the original three-button calibration");
    Check(Math.Abs(largest.SortSize-maxSize)<tolerance && Math.Abs(largest.SortGap-px*.10f)<tolerance,
        "Maximum preserves both original button size and gap");
    float lastSize=0;
    foreach(int size in Enumerable.Range(-1,103))
    {
        var on=new InventoryWindowLayout(cols,rowCount,px,py,cw,ch,8,true,size);
        var off=new InventoryWindowLayout(cols,rowCount,px,py,cw,ch,8,false,size);
        float groupWidth=on.SortToolbarLength;
        float sortEnd=on.SortButtonOffset(2)+on.SortSize;
        float mergeStart=on.SortButtonOffset(InventoryWindowLayout.MergeButtonIndex);
        Check(Math.Abs(on.SortButtonOffset(0))<tolerance &&
            Math.Abs(on.SortButtonOffset(1)-(on.SortSize+on.SortGap))<tolerance &&
            Math.Abs(on.SortButtonOffset(2)-2*(on.SortSize+on.SortGap))<tolerance,
            "The three sorting buttons retain the original pitch");
        Check(Math.Abs(mergeStart-sortEnd-on.SortGroupGap)<tolerance &&
            on.SortGroupGap>on.SortGap && Math.Abs(groupWidth-mergeStart-on.SortSize)<tolerance,
            "Only the combine action has a larger preceding gap");
        Check(on.SortDividerThickness>0 && on.SortDividerLength>0 && on.SortDividerLength<on.SortSize &&
            on.SortDividerOffset>sortEnd && on.SortDividerOffset+on.SortDividerThickness<mergeStart &&
            Math.Abs(on.SortDividerOffset+on.SortDividerThickness*.5f-(sortEnd+mergeStart)*.5f)<tolerance,
            "Divider is centered between groups and never touches either button");
        Check(Math.Abs(on.SortGroupGap/on.SortGap-2.4f)<tolerance &&
            Math.Abs(on.SortDividerThickness/on.SortGap-.18f)<tolerance &&
            Math.Abs(on.SortDividerLength/on.SortSize-.70f)<tolerance,
            "Group gap and divider scale with the toolbar");
        Check(Math.Abs(off.SortToolbarLength-groupWidth)<tolerance &&
            Math.Abs(off.SortButtonOffset(3)-mergeStart)<tolerance &&
            Math.Abs(off.SortDividerOffset-on.SortDividerOffset)<tolerance &&
            Math.Abs(off.SortDividerLength-on.SortDividerLength)<tolerance &&
            Math.Abs(off.SortDividerThickness-on.SortDividerThickness)<tolerance,
            "Detached orientation uses precisely the same groups and divider");
        Check(on.SortSize>=lastSize-tolerance && on.SortSize<=maxSize+tolerance,
            "Slider size is monotonic and clamped");
        lastSize=on.SortSize;
        Check(on.SortButtonX>=0 && Math.Abs(on.SortX+on.SortButtonX+groupWidth-(on.Padding+on.GridWidth))<tolerance,
            "Right edge of fourth button matches right edge of ordinary grid");
        Check(Math.Abs(on.SortButtonY+on.SortSize-on.SortHeight)<tolerance,
            "Buttons retain bottom alignment");
        Check(Math.Abs(on.SortSize-off.SortSize)<tolerance && Math.Abs(on.SortGap-off.SortGap)<tolerance,
            "Same button dimensions and spacing in both sidebar modes");
        Check(off.SortX>=off.Width && off.SortY==0 &&
            Math.Abs(off.SortButtonY+groupWidth+off.SortButtonY-off.SortHeight)<tolerance &&
            Math.Abs(off.SortButtonX+off.SortSize+off.SortButtonX-off.SortWidth)<tolerance,
            "Detached frame precisely surrounds vertical stack");
        Check(off.SortHeight<off.Height && on.Width==largest.Width && on.Height==largest.Height &&
            ContainerWindowLayout.MainWidth(on)==off.Width,
            "Slider does not resize inventory or chest docking footprint");
        if(size<=0) Check(Math.Abs(on.SortSize-smallest.SortSize)<tolerance,"Clamp below minimum");
        if(size>=100) Check(Math.Abs(on.SortSize-largest.SortSize)<tolerance,"Clamp above maximum");
        if(size==50) Check(Math.Abs(on.SortSize-(smallest.SortSize+largest.SortSize)*.5f)<tolerance,
            "Default slider is midpoint");
    }
}
Console.WriteLine("Sorting button size, alignment and action-group separator tests passed.");

// Protected destinations are filled from ordinary cells, in native hotbar
// order first and saved quick-slot order second. They can never be donors.
{
    var grid=new SlotLayout(8,4);
    var roles=StackConsolidation.Roles(grid,new[]{10,11,0,10,26,-1,99},true);
    Check(roles[0]==StackCellRole.Hotbar && roles[10]==StackCellRole.QuickSlot &&
        roles[11]==StackCellRole.QuickSlot && roles[26]==StackCellRole.Excluded,"Priority role precedence");
    Check(StackConsolidation.Roles(grid,new[]{10},false)[26]==StackCellRole.Ordinary,
        "Former equipment cell ordinary with sidebar hidden");
    roles[15]=StackCellRole.Excluded; // actual equipped item anywhere
    var counts=new int[grid.Capacity];
    var kinds=new int[grid.Capacity];
    var limits=new int[grid.Capacity];
    foreach(var entry in new[]{(0,3,1),(1,5,1),(2,6,2),(8,8,1),(9,10,1),(10,4,1),
        (12,7,1),(13,2,1),(14,5,1),(15,5,1),(16,7,2),(26,4,1),(27,3,1)})
    {
        counts[entry.Item1]=entry.Item2; kinds[entry.Item1]=entry.Item3; limits[entry.Item1]=10;
    }
    Check(StackConsolidation.TryPlan(counts,limits,roles,(a,b)=>kinds[a]==kinds[b],out var plan),"Valid consolidation");
    Check(plan[0]==10 && plan[1]==10 && plan[10]==10 && plan[2]==10,"Hotbar and quick slots replenished first");
    Check(plan[8]==0 && plan[9]==0 && plan[12]==10 && plan[13]==0 && plan[14]==4 &&
        plan[16]==3,"Ordinary compatible stacks consolidated without moving survivors");
    Check(plan[11]==0 && plan[15]==5 && plan[26]==4 && plan[27]==3,"Empty, equipped and reserved cells untouched");
    Check(plan.Sum()==counts.Sum(),"Total conserved");
    Check(StackConsolidation.TryPlan(plan,limits,roles,(a,b)=>kinds[a]==kinds[b],out var stable) &&
        stable.SequenceEqual(plan),"Repeated consolidation is idempotent");
    var scarce=(int[])counts.Clone();
    Array.Clear(scarce,8,scarce.Length-8);
    scarce[8]=8; scarce[10]=4; // only 8 units available for protected stacks
    Check(StackConsolidation.TryPlan(scarce,limits,roles,(a,b)=>kinds[a]==kinds[b],out var partial) &&
        partial[0]==10 && partial[1]==6 && partial[10]==4 && partial[8]==0,
        "Scarce stock prioritizes hotbar without taking from quick slots");
    var invalid=(int[])counts.Clone(); invalid[8]=11;
    Check(!StackConsolidation.TryPlan(invalid,limits,roles,(a,b)=>true,out _),"Reject overfull snapshot");
    Check(StackConsolidation.TryPlan(counts,limits,roles,(a,b)=>false,out var incompatible) &&
        incompatible.SequenceEqual(counts),"Incompatible stacks never change");
}
{
    var random=new Random(2612);
    for(int trial=0;trial<800;trial++)
    {
        var grid=new SlotLayout(8,6);
        var roles=StackConsolidation.Roles(grid,new[]{10,16,24,31},trial%2==0,new[]{11,18,28,40});
        roles[19]=StackCellRole.Excluded;
        var kinds=Enumerable.Range(0,grid.Capacity).Select(_=>random.Next(5)).ToArray();
        var limits=kinds.Select(k=>k==0?1:10+k*5).ToArray();
        var counts=limits.Select(n=>random.Next(n+1)).ToArray();
        Check(StackConsolidation.TryPlan(counts,limits,roles,(a,b)=>kinds[a]==kinds[b],out var plan),
            "Randomized plan valid");
        for(int k=0;k<5;k++)
            Check(counts.Where((_,i)=>kinds[i]==k).Sum()==plan.Where((_,i)=>kinds[i]==k).Sum(),"Each identity conserved");
        for(int i=0;i<plan.Length;i++)
        {
            Check(plan[i]>=0 && plan[i]<=limits[i] && (counts[i]!=0 || plan[i]==0),"No overfill or new stacks");
            if(roles[i]==StackCellRole.Excluded) Check(plan[i]==counts[i],"Excluded records unchanged");
            if(roles[i]==StackCellRole.Hotbar || roles[i]==StackCellRole.QuickSlot || roles[i]==StackCellRole.ManualLock)
            {
                Check(plan[i]>=counts[i],"Never drain protected cells");
                if(plan[i]>0 && plan[i]<limits[i])
                    Check(!Enumerable.Range(0,plan.Length).Any(j=>roles[j]==StackCellRole.Ordinary &&
                        plan[j]>0 && kinds[j]==kinds[i]),"No ordinary supply remains for partial protected stack");
            }
        }
        Check(StackConsolidation.TryPlan(plan,limits,roles,(a,b)=>kinds[a]==kinds[b],out var repeat) &&
            plan.SequenceEqual(repeat),"Randomized plan stable");
    }
}
Console.WriteLine("Stack consolidation priority and conservation tests passed.");

{
    string PrefabName(object p)=>(p as MergePrefab)?.Name;
    var identity=StackIdentity.Resolve(typeof(MergeMock),PrefabName);
    Check(identity!=null && StackIdentity.Resolve(typeof(MockItem),PrefabName)==null,"Resolve only known identity shape");
    var first=new MergeMock {m_stack=3,m_gridPos=0};
    var second=new MergeMock {m_stack=8,m_gridPos=8};
    first.m_customData["a"]="1"; first.m_customData["b"]="2";
    second.m_customData["b"]="2"; second.m_customData["a"]="1";
    second.m_unknown=new object(); second.m_lastAttackTime=123;
    second.m_dropPrefab=new MergePrefab{Name="Wood(Clone)"};
    Check(!ReferenceEquals(first.m_shared,second.m_shared) && !ReferenceEquals(first.m_dropPrefab,second.m_dropPrefab) &&
        identity.Compatible(first,second),"Independent shared/prefab references, transient state, quantity, position and dictionary order allowed");
    second.m_quality=2; Check(identity.Mismatch(first,second)=="m_quality","Different quality blocked"); second.m_quality=1;
    second.m_worldLevel=1; Check(identity.Mismatch(first,second)=="m_worldLevel","Different world level blocked"); second.m_worldLevel=0;
    second.m_variant=1; Check(identity.Mismatch(first,second)=="m_variant","Different variants blocked"); second.m_variant=0;
    second.m_durability=50; Check(identity.Compatible(first,second),"Irrelevant durability of resources ignored");
    first.m_shared.m_useDurability=true; second.m_shared.m_useDurability=true;
    Check(identity.Mismatch(first,second)=="durability","Different meaningful durability blocked"); second.m_durability=100;
    second.m_shared.m_useDurability=false; Check(identity.Mismatch(first,second)=="durability mode","Different durability modes blocked");
    first.m_shared.m_useDurability=false;
    second.m_customData["a"]="3"; Check(identity.Mismatch(first,second)=="custom data","Different custom data blocked"); second.m_customData["a"]="1";
    second.m_crafterName="other"; Check(identity.Mismatch(first,second)=="crafter name","Different crafter blocked"); second.m_crafterName=null;
    second.m_crafterID=123; Check(identity.Mismatch(first,second)=="m_crafterID","Different crafter ID blocked"); second.m_crafterID=0;
    second.m_dropPrefab=new MergePrefab{Name="FineWood"}; Check(identity.Mismatch(first,second)=="prefab name","Different prefab blocked");
    second.m_dropPrefab=null; Check(identity.Compatible(first,second),"Missing prefab reference uses shared item name");
    second.m_dropPrefab=new MergePrefab{Name="Wood"};
    second.m_shared.m_name="$item_finewood"; Check(identity.Mismatch(first,second)=="item name","Different item name blocked");
    second.m_shared.m_name="$item_wood";
    Check(identity.Compatible(first,second),"Equivalent metadata after reset, including null/empty crafter name");
    Check(identity.Compatible(new MergeMock{m_customData=null},new MergeMock()),"Null and empty custom data equivalent");

    // Reproduce reported wood stacks: same initial split, then a different
    // stack from the chest (different shared/prefab objects and runtime state).
    var grid=new SlotLayout(8,6);
    var roles=StackConsolidation.Roles(grid,new[]{15},true);
    int hotbar=7,quick=15,ordinary=31,other=39;
    var wood=new MergeMock[grid.Capacity];
    wood[hotbar]=new MergeMock{m_stack=25};
    wood[quick]=new MergeMock{m_stack=13,m_shared=wood[hotbar].m_shared,m_dropPrefab=wood[hotbar].m_dropPrefab};
    wood[ordinary]=new MergeMock{m_stack=12,m_shared=wood[hotbar].m_shared,m_dropPrefab=wood[hotbar].m_dropPrefab};
    var counts=wood.Select(i=>i?.m_stack??0).ToArray();
    var limits=Enumerable.Repeat(50,grid.Capacity).ToArray();
    bool Match(int a,int b)=>identity.Compatible(wood[a],wood[b]);
    Check(StackConsolidation.TryPlan(counts,limits,roles,Match,out var step1) &&
        step1[hotbar]==37 && step1[quick]==13 && step1[ordinary]==0,"Reported first split fills hotbar");
    wood[ordinary]=new MergeMock{m_stack=25,m_durability=0,m_lastAttackTime=12,m_unknown=new object(),m_crafterName=null};
    step1[ordinary]=25;
    Check(StackConsolidation.TryPlan(step1,limits,roles,Match,out var step2) &&
        step2[hotbar]==50 && step2[quick]==25 && step2[ordinary]==0 && step2.Sum()==75,
        "Reported second independent stack fills hotbar then quick slot, donor removed");
    wood[other]=new MergeMock{m_stack=25,m_durability=0};
    step2[other]=25;
    Check(StackConsolidation.TryPlan(step2,limits,roles,Match,out var step3) &&
        step3[hotbar]==50 && step3[quick]==50 && step3[ordinary]==0 && step3[other]==0 && step3.Sum()==100,
        "Remaining half fills quick slot without moving either protected stack");
    // The failed previous experiment left two protected partial stacks and
    // two ordinary half stacks. One click must fill both protected stacks.
    var original=new int[grid.Capacity];
    original[hotbar]=37; original[quick]=13; original[ordinary]=25; original[other]=25;
    Check(StackConsolidation.TryPlan(original,limits,roles,Match,out var repaired) &&
        repaired[hotbar]==50 && repaired[quick]==50 && repaired[ordinary]==0 && repaired[other]==0,
        "Reported two-donor failure also repaired in a single click");
    original[ordinary]=original[other]=0;
    Check(StackConsolidation.TryPlan(original,limits,roles,Match,out var protectedOnly) &&
        protectedOnly.SequenceEqual(original),"Protected stacks cannot drain each other");

    var third=new MergeMock{m_stack=4,m_gridPos=9};
    var live=new List<MergeMock>{first,second,third};
    var snapshot=live.ToArray(); var before=new[]{3,8,4}; var after=new[]{10,0,5};
    int notifications=0;
    try
    {
        StackMergeTransaction.TryApply(live,snapshot,before,after,i=>i.m_stack,(i,n)=>i.m_stack=n,()=>
        { notifications++; throw new InvalidOperationException("test notification failure"); });
        throw new Exception("Expected rollback");
    }
    catch(InvalidOperationException) {}
    Check(live.SequenceEqual(snapshot) && live.Select(i=>i.m_stack).SequenceEqual(before),"Notification failure restores records and quantities");
    Check(notifications==1,"Exactly one notification attempt");
    Check(!StackMergeTransaction.TryApply(live,snapshot,before,new[]{10,0,6},i=>i.m_stack,(i,n)=>i.m_stack=n,()=>notifications++),
        "Reject quantity-changing transaction");
    Check(StackMergeTransaction.TryApply(live,snapshot,before,after,i=>i.m_stack,(i,n)=>i.m_stack=n,()=>notifications++),
        "Successful commit");
    Check(live.Count==2 && ReferenceEquals(live[0],first) && ReferenceEquals(live[1],third) &&
        first.m_stack==10 && third.m_stack==5 && first.m_gridPos==0 && third.m_gridPos==9 && notifications==2,
        "Only depleted donor removed, surviving references and positions preserved");
    Check(!StackMergeTransaction.TryApply(live,snapshot,before,after,i=>i.m_stack,(i,n)=>i.m_stack=n,()=>notifications++),
        "Reject stale snapshot");
}
Console.WriteLine("Stack identity and transactional rollback tests passed.");


 // Manual locks: coordinate persistence and independent opt-in policies.
{
    var grid=new SlotLayout(8,6);
    string raw="7,5;2,1;2,1;0,0;31,31;no;1,-1;32,1";
    Check(SlotLockPolicy.Encode(SlotLockPolicy.Decode(raw))=="0,0;2,1;7,5;31,31",
        "Stable coordinate encoding ignores malformed entries and duplicates");
    Check(SlotLockPolicy.ActiveCells(raw,grid,false,true).Length==0,"Default disabled ignores stored locks");
    Check(SlotLockPolicy.ActiveCells(raw,grid,true,true).SequenceEqual(new[]{0,10}),
        "Only visible ordinary coordinates active with sidebar");
    Check(SlotLockPolicy.ActiveCells(raw,grid,true,false).SequenceEqual(new[]{0,10,47}),
        "Former equipment coordinates can be manually locked with sidebar hidden");
    Check(SlotLockPolicy.ActiveCells(raw,new SlotLayout(8,7),true,true).SequenceEqual(new[]{0,10,47}),
        "Coordinates survive purchased rows and equipment layout changes");
    Check(SlotLockPolicy.ActiveCells(raw,new SlotLayout(10,6),true,false).SequenceEqual(new[]{0,12,57}),
        "Coordinates do not drift when width changes");
    Check(SlotLockPolicy.Toggle(raw,grid,2,1,false,true)==raw &&
        SlotLockPolicy.Toggle(raw,grid,7,5,true,true)==raw,"Disabled and equipment toggles ignored");
    var changed=SlotLockPolicy.Toggle(raw,grid,2,1,true,true);
    Check(!SlotLockPolicy.Decode(changed).Contains(34) && SlotLockPolicy.Decode(changed).Contains(167) &&
        SlotLockPolicy.Decode(changed).Contains(1023),"Unlock only selected coordinate, dormant entries retained");
    changed=SlotLockPolicy.Toggle(changed,grid,3,2,true,true);
    Check(SlotLockPolicy.ActiveCells(changed,grid,true,true).SequenceEqual(new[]{0,19}),
        "Toggle empty or occupied coordinate identically");

    var locks=new[]{10,18,19,25,47,999,-1};
    var pinned=InventorySortOrder.ProtectedCells(grid,new[]{10,12},true,locks);
    Check(pinned[10] && pinned[18] && pinned[19] && pinned[25] && pinned[47] && !pinned[20],
        "Manual locks union with hotbar, quick slots and equipment");
    var ids=Enumerable.Repeat(-1,grid.Capacity).ToArray();
    ids[18]=0; ids[20]=1; ids[22]=2;
    var keys=new[]{new InventorySortItem("Z",1,0),new InventorySortItem("A",3,1),new InventorySortItem("B",2,0)};
    foreach(var mode in new[]{InventorySortMode.Name,InventorySortMode.Weight,InventorySortMode.Category})
    {
        Check(InventorySortOrder.TryPlan(ids,pinned,keys,mode,out var sorted) &&
            sorted[18]==0 && sorted[19]==-1 && sorted[25]==-1 &&
            sorted.Where(i=>i>=0).OrderBy(i=>i).SequenceEqual(new[]{0,1,2}),
            "Every sorting mode preserves empty and occupied locks");
    }
    var roles=StackConsolidation.Roles(grid,new[]{10,12},true,locks);
    Check(roles[0]==StackCellRole.Hotbar && roles[10]==StackCellRole.QuickSlot &&
        roles[18]==StackCellRole.ManualLock && roles[47]==StackCellRole.Excluded &&
        StackConsolidation.Roles(grid,new[]{10},false,locks)[47]==StackCellRole.ManualLock,
        "Role precedence and independent sidebar");
    var counts=new int[grid.Capacity]; var limits=Enumerable.Repeat(50,grid.Capacity).ToArray();
    counts[0]=40; counts[10]=40; counts[18]=40; counts[20]=25; counts[21]=20;
    Check(StackConsolidation.TryPlan(counts,limits,roles,(a,b)=>true,out var merged) &&
        merged[0]==50 && merged[10]==50 && merged[18]==50 && merged[19]==0 && merged[20]==0 && merged[21]==15 &&
        merged.Sum()==counts.Sum(),"Top up hotbar, quick slots, manual locks, then ordinary cells");
    counts[20]=25; counts[21]=0;
    Check(StackConsolidation.TryPlan(counts,limits,roles,(a,b)=>true,out var scarce) &&
        scarce[0]==50 && scarce[10]==50 && scarce[18]==45 && scarce[20]==0,
        "Scarce supply uses manual lock only after existing higher priorities");
    counts[20]=counts[21]=0;
    Check(StackConsolidation.TryPlan(counts,limits,roles,(a,b)=>true,out var unchanged) &&
        unchanged.SequenceEqual(counts),"Manual locks never donate or drain each other");
    var defaultRoles=StackConsolidation.Roles(grid,new[]{10,12},true,SlotLockPolicy.ActiveCells(raw,grid,false,true));
    Check(defaultRoles[18]==StackCellRole.Ordinary,"Disabled restores original merge behavior");
}
{
    const int w=8,h=6;
    var grid=new SlotLayout(w,h);
    var occupied=new bool[grid.Capacity];
    occupied[10]=true;
    foreach(bool equipment in new[]{false,true})
    foreach(bool reserve in new[]{false,true})
    {
        var mask=ReservationPolicy.ReservedCells(w,h,equipment,reserve?new[]{10,11,12}:null);
        Check(ReservationPolicy.CountAvailable(occupied,mask)==grid.Capacity-1-(equipment?6:0)-(reserve?2:0),
            "Independent equipment and manual reservation flags; occupied locks not double counted");
        Check(ReservationPolicy.RedirectPlacement(occupied,mask,w,h,true,11,false)==(reserve?0:11),
            "Automatic placement reroutes only if the corresponding reservation is enabled");
        Check(ReservationPolicy.RedirectPlacement(occupied,mask,w,h,true,8,false)==8,
            "Native uncontested placement unchanged");
        Check(ReservationPolicy.RedirectPlacement(occupied,mask,w,h,true,-1,false)==-1,
            "Do not invent placement when native search fails");
    }
    var reserved=ReservationPolicy.ReservedCells(w,h,true,new[]{10,11,12});
    var full=Enumerable.Repeat(true,grid.Capacity).ToArray(); full[11]=false; full[47]=false;
    Check(ReservationPolicy.CountAvailable(full,reserved)==0 && ReservationPolicy.FindAvailable(full,reserved,w,h,true)==-1,
        "Automatic additions cannot fill only-reserved empty cells");
    Check(ReservationPolicy.RedirectPlacement(full,reserved,w,h,true,11,false)==-1 &&
        ReservationPolicy.RedirectPlacement(full,reserved,w,h,true,11,true)==11,
        "Normal addition denied; grave or post-craft fallback preserved");
    full[20]=false;
    Check(ReservationPolicy.RedirectPlacement(full,reserved,w,h,true,11,true)==20,
        "Grave prefers unreserved cells when available");
    Check(ReservationPolicy.RedirectPlacement(full,reserved,w,h,true,47,false,11)==11,
        "Upgrade can reuse its original locked coordinate");
    Check(ReservationPolicy.Fits(5,50,0,10),"An existing partial locked stack can receive compatible quantity");
    var explicitMask=ReservationPolicy.ReservedCells(w,h,true,null);
    Check(ReservationPolicy.RedirectPlacement(full,explicitMask,w,h,true,11,false)==11,
        "Explicit chest drop bypasses manual reservation but not equipment reservation");
    var equipmentItems=Enumerable.Repeat(-1,grid.Capacity).ToArray();
    equipmentItems[42]=0;
    var kinds=new[]{-1};
    var arranged=EquipmentOrder.Arrange(equipmentItems,kinds,w,new[]{8,9,10});
    Check(arranged[8]==-1 && arranged[9]==-1 && arranged[10]==-1 && arranged[11]==0,
        "Equipment evacuation does not fill reserved manual locks");
    var crowded=Enumerable.Range(0,grid.Capacity).ToArray();
    var crowdedKinds=Enumerable.Repeat(-1,grid.Capacity).ToArray(); crowdedKinds[10]=0;
    var protectedOrigin=EquipmentOrder.Arrange(crowded,crowdedKinds,w,new[]{10});
    Check(protectedOrigin.SequenceEqual(crowded),"Full inventory defers equipment swap rather than fill locked origin");
}
// Take All visits source positions before its normal placement fallback.
// Both manual and equipment reservation are independent; only ordinary
// batch transfers are blocked at this first positional attempt.
{
    const int w=8,h=6;
    var occupied=new bool[w*h];
    int lockedCell=11,lockedStack=10,equipmentCell=47,normalCell=8;
    occupied[lockedStack]=true;
    foreach(bool equipment in new[]{false,true})
    foreach(bool manual in new[]{false,true})
    {
        var mask=ReservationPolicy.ReservedCells(w,h,equipment,manual?new[]{lockedCell,lockedStack}:null);
        Check(ReservationPolicy.BlockBatchPosition(true,false,false,occupied,mask,lockedCell)==manual,
            "Ordinary Take All must not place into an empty manual reservation");
        Check(ReservationPolicy.BlockBatchPosition(true,false,false,occupied,mask,equipmentCell)==equipment,
            "Ordinary Take All must respect equipment reservation independently");
        Check(!ReservationPolicy.BlockBatchPosition(true,false,false,occupied,mask,lockedStack),
            "Native stacking at an occupied locked coordinate remains allowed");
        Check(!ReservationPolicy.BlockBatchPosition(true,false,false,occupied,mask,normalCell),
            "Unreserved same-position Take All unchanged");
        Check(!ReservationPolicy.BlockBatchPosition(false,false,false,occupied,mask,lockedCell),
            "No positional block outside batch transfer");
        Check(!ReservationPolicy.BlockBatchPosition(true,true,false,occupied,mask,lockedCell) &&
            !ReservationPolicy.BlockBatchPosition(true,true,false,occupied,mask,equipmentCell),
            "Grave recovery never blocks a native positional placement");
        Check(!ReservationPolicy.BlockBatchPosition(true,false,true,occupied,mask,lockedCell),
            "Explicit manual drop is not a batch placement");
    }
    var reserved=ReservationPolicy.ReservedCells(w,h,true,new[]{lockedCell});
    var tight=Enumerable.Repeat(true,w*h).ToArray();
    tight[lockedCell]=false; tight[equipmentCell]=false;
    Check(ReservationPolicy.BlockBatchPosition(true,false,false,tight,reserved,lockedCell) &&
        ReservationPolicy.FindAvailable(tight,reserved,w,h,true)==-1,
        "When only reserved cells remain, neither positional nor fallback placement is possible");
    tight[normalCell]=false;
    Check(ReservationPolicy.BlockBatchPosition(true,false,false,tight,reserved,lockedCell) &&
        ReservationPolicy.FindAvailable(tight,reserved,w,h,true)==normalCell,
        "After a rejected same-coordinate move, fallback finds an ordinary empty cell");
}
Console.WriteLine("Take All positional reservation tests passed.");

Console.WriteLine("Manual slot lock persistence, priority, independent reservation and recovery tests passed.");

// Container actions use the existing planners without ANY player cell protection.
foreach(var size in new[]{(1,1),(2,1),(3,1),(5,2),(6,4),(8,4),(8,5),(5,8)})
{
    int w=size.Item1,h=size.Item2;
    Check(ContainerActionPolicy.TryCapacity(w,h,out int n)&&n==w*h,"Container dimensions, including single-slot gifts");
    var ids=Enumerable.Repeat(-1,n).ToArray();
    int occupied=Math.Min(n,3);
    var keys=Enumerable.Range(0,occupied)
        .Select(i=>new InventorySortItem("item"+(occupied-i),i+1,occupied-i)).ToArray();
    for(int i=0;i<occupied;i++) ids[n-1-i]=i;
    foreach(var mode in new[]{InventorySortMode.Name,InventorySortMode.Weight,InventorySortMode.Category})
    {
        Check(InventorySortOrder.TryPlan(ids,new bool[n],keys,mode,out var plan),"Container permutation");
        Check(plan.Take(occupied).SequenceEqual(Enumerable.Range(0,occupied).Reverse()) &&
            plan.Skip(occupied).All(id=>id==-1),"Every container cell participates including first row");
        Check(InventorySortOrder.TryPlan(plan,new bool[n],keys,mode,out var repeat)&&repeat.SequenceEqual(plan),
            "Container sorting idempotent");
    }
    var counts=new int[n]; var limits=new int[n]; var roles=new StackCellRole[n];
    counts[0]=25;limits[0]=50;
    if(n>1){counts[n-1]=25;limits[n-1]=50;}
    Check(StackConsolidation.TryPlan(counts,limits,roles,(a,b)=>true,out var merged),"Container stack plan");
    Check(merged.Sum()==counts.Sum()&&merged[0]==(n>1?50:25)&&(n==1||merged[n-1]==0),
        "Container combines across first row into earliest occupied cell");
    Check(StackConsolidation.TryPlan(counts,limits,roles,(a,b)=>false,out var unchanged)&&unchanged.SequenceEqual(counts),
        "Incompatible container stacks never merge");
}
Check(!ContainerActionPolicy.TryCapacity(0,2,out _)&&!ContainerActionPolicy.TryCapacity(33,2,out _),"Invalid container capacities");
for(int bits=0;bits<1024;bits++)
{
    bool B(int flag)=>(bits&flag)!=0;
    bool allowed=ContainerActionPolicy.CanEdit(B(1),B(2),B(4),B(8),B(16),B(32),B(64),B(128),B(256),B(512));
    Check(allowed==(bits==831),"Container mutation gate: requires current open, owned, in-use, valid, non-grave, non-loading inventory with native save callback");
}
Check(ContainerActionPolicy.CurrentCopy(new byte[]{1,2,3},new byte[]{1,2,3},false),"Current saved container");
Check(!ContainerActionPolicy.CurrentCopy(new byte[]{1,2,3},new byte[]{1,2,4},false),"Never overwrite stale saved data");
Check(ContainerActionPolicy.CurrentCopy(null,new byte[]{1},true),"New empty container");
Check(!ContainerActionPolicy.CurrentCopy(null,new byte[]{1},false),"Unsaved nonempty container refused");
Check(!ContainerActionPolicy.CurrentCopy(new byte[]{1},null,false),"Missing local snapshot refused");
foreach(int slider in new[]{0,50,100})
foreach(bool equipment in new[]{false,true})
{
    var bag=new InventoryWindowLayout(8,6,100,100,90,90,8,equipment,slider);
    var det=new InventoryWindowLayout(8,6,100,100,90,90,0,false,slider);
    var dock=ContainerWindowLayout.Below(40,550,ContainerWindowLayout.MainWidth(bag),420,0,46,100);
    var bar=ContainerWindowLayout.ArrangeToolbar(dock,bag,1,1);
    Check(Math.Abs(bar.Left-dock.Left-dock.Width-(det.SortX-det.Width))<.001f&&bar.Top==dock.Top&&
        Math.Abs(bar.Width-det.SortWidth)<.001f&&Math.Abs(bar.Height-det.SortHeight)<.001f,
        "Chest toolbar exactly matches detached bag size and aligns just outside the upper-right edge");
    Check(bar.Fits(2000,0)&&!bar.Fits(bar.Left+bar.Width-1,0)&&!bar.Fits(2000,bar.Top-bar.Height+1),
        "Toolbar must fit in canvas without crossing bounds");
    var scaled=ContainerWindowLayout.ArrangeToolbar(dock,bag,.9f,.8f);
    Check(Math.Abs(scaled.Width-bar.Width*.9f)<.001f&&Math.Abs(scaled.Height-bar.Height*.8f)<.001f,
        "Container toolbar independently maps the fixed native scale");
}
{
    var identity=StackIdentity.Resolve(typeof(MergeMock),p=>((MergePrefab)p)?.Name);
    var a=new MergeMock{m_stack=25};var b=new MergeMock{m_stack=25,m_cheated=true};
    Check(!identity.Compatible(a,b)&&identity.Mismatch(a,b)=="m_cheated","Preserve per-stack cheat flag");
    b.m_cheated=false;
    Check(identity.Compatible(a,b),"Equal cheat flags do not block compatible stacks");
}
Console.WriteLine("Container action ownership, stale snapshots, all-cell sorting and merging, and detached toolbar tests passed.");

foreach(var width in new[]{24f,49f,105f,151f,320f})
foreach(var count in new[]{0,1,2,3,7,40,181})
{
    var recipeGrid=new CraftRecipeLayout(count,width);
    Check(recipeGrid.Columns>=1 && recipeGrid.Columns<=5,"Recipe grid column bounds");
    Check(recipeGrid.Rows==(count+recipeGrid.Columns-1)/recipeGrid.Columns,"Recipe grid row count");
    for(int i=0;i<count;i++)
    {
        Check(recipeGrid.X(i)>=0 && recipeGrid.X(i)+recipeGrid.Cell<=width+.01f,"Recipe grid fits width");
        Check(recipeGrid.Y(i)>=0 && recipeGrid.Y(i)+recipeGrid.Cell<=recipeGrid.Height+.01f,"Recipe grid fits height");
        if(i>0 && i%recipeGrid.Columns!=0)Check(recipeGrid.X(i)>recipeGrid.X(i-1),"Recipe grid column order");
        if(i>=recipeGrid.Columns)Check(recipeGrid.Y(i)>recipeGrid.Y(i-recipeGrid.Columns),"Recipe grid row order");
    }
}
Check(new CraftRecipeLayout(0,160).Height==0,"Empty recipe grid");
Check(new CraftRecipeLayout(7,150).Columns==3,"Three recipe columns");
foreach(int count in new[]{0,1,5,17,23,100})
{
    var grid=new CraftRecipeLayout(count,150);
    foreach(float scale in new[]{.75f,1f,1.5f})
    foreach(float padding in new[]{0f,8f,20f})
    {
        const float viewport=400,nativeList=500;
        var area=grid.ScrollArea(viewport,nativeList,nativeList*scale+padding,scale);
        float required=(grid.Height+4)*scale+padding;
        Check(area.ContentHeight>=viewport,"Recipe grid content must fill the viewport even when short");
        Check(area.ListHeight>=grid.Height+4,"Recipe grid content contains all rows and margins");
        Check(area.Fits==(required<=viewport),"Recipe grid fit follows scaled content height");
        Check(Math.Abs(area.ContentHeight-Math.Max(viewport,required))<.01f,"No unnecessary scrollbar or clipping");
        Check(Math.Abs(area.ContentHeight-(area.ListHeight*scale+padding))<.01f,"Nested scroll padding is preserved");
        if(area.Fits)Check(Math.Abs(area.ContentHeight-viewport)<.01f,"Short recipe grid is exactly viewport-sized for top alignment");
    }
}
Console.WriteLine("Crafting recipe grid layout tests passed.");

Check(CraftSearchText.Matches("Железный топор",CraftSearchText.Terms("  ТОП  желез  ")),"Localized multiple terms in either order");
Check(CraftSearchText.Matches("Мёд",CraftSearchText.Terms("мед")),"Cyrillic yo and e");
Check(CraftSearchText.Matches("Schöne Äxte",CraftSearchText.Terms("schone ax")),"German combining accents");
Check(CraftSearchText.Matches("Cafe\u0301",CraftSearchText.Terms("CAFÉ")),"Precomposed and decomposed form");
Check(!CraftSearchText.Matches("Iron axe",CraftSearchText.Terms("iron bow")),"Every term must match");
Check(CraftSearchText.Same(CraftSearchText.Terms("  WOOD "),CraftSearchText.Terms("wood")),"Equivalent queries need no rebuild");
var craftSearchOriginal=new List<string>{"Wood arrow","Iron axe","Iron arrow","Bow",null};
var craftSearchResult=CraftSearchText.Filter(craftSearchOriginal,CraftSearchText.Terms("ARROW"),n=>n);
Check(craftSearchResult.Count==3 && craftSearchResult[0]=="Wood arrow" && craftSearchResult[1]=="Iron arrow" && craftSearchResult[2]==null,"Stable match order and unknown metadata fallback");
Check(craftSearchOriginal.Count==5 && craftSearchOriginal[1]=="Iron axe","Filtering does not mutate native input");
Check(ReferenceEquals(craftSearchOriginal,CraftSearchText.Filter(craftSearchOriginal,CraftSearchText.Terms("  "),n=>n)),"Whitespace query preserves native input");
Check(CraftSearchText.Filter(new List<string>{"Wood","Stone"},CraftSearchText.Terms("zzz"),n=>n).Count==0,"No matches produces empty native input");
Console.WriteLine("Crafting recipe text matching and non-mutating filter tests passed.");

var textFocus=new TextEntryFocus();
Check(!textFocus.Blocks(true,false,100),"Unfocused field does not block");
textFocus.Enter(100);
Check(textFocus.Blocks(true,true,100),"Selection and typing block gameplay now");
Check(textFocus.Blocks(true,true,101),"Focus continues across frames and native recipe refreshes");
textFocus.Leave(101);
Check(textFocus.Blocks(true,false,101),"Escape/submit/blur does not leak to gameplay on the releasing frame");
Check(!textFocus.Blocks(true,false,102),"Unfocused field restores input on next frame");
textFocus.Enter(103);
Check(!textFocus.Blocks(false,true,103),"Hidden or disconnected field cannot hold the game input lock");
Check(!textFocus.Blocks(true,false,104),"Reopened field has no stale capture");
Check(textFocus.Blocks(true,true,105),"New focus acquired without explicit selection callback");
Check(textFocus.Blocks(true,false,106),"Lost focus detected by polling also protects the release frame");
Check(!textFocus.Blocks(true,false,107),"Polling release never locks future gameplay");
textFocus.Enter(108);textFocus.Reset();
Check(!textFocus.Blocks(true,false,108),"Destroyed search field clears capture immediately");
Console.WriteLine("Recipe text input focus lifetime tests passed.");

// Independent composable recipe sorts, including entries with incomplete
// metadata, native order ties and repeated/missing item names.
var recipeSortKeys=new[]{
    new CraftRecipeSortKey("Oak",2,3,false),
    new CraftRecipeSortKey("Apple",1,2,true),
    new CraftRecipeSortKey("Birch",2,1,true),
    new CraftRecipeSortKey("apple",1,2,true),
    new CraftRecipeSortKey(null,null,null,null),
    new CraftRecipeSortKey("Ash",1,1,false)
};
void RecipeOrder(CraftRecipeSort flags,params int[] expected)
{
    Check(CraftRecipeOrder.Order(recipeSortKeys,flags).SequenceEqual(expected),"Recipe sort "+flags);
}
RecipeOrder(CraftRecipeSort.None,0,1,2,3,4,5);
RecipeOrder(CraftRecipeSort.Name,1,3,5,2,0,4);
RecipeOrder(CraftRecipeSort.Type,1,3,5,0,2,4);
RecipeOrder(CraftRecipeSort.Level,2,5,1,3,0,4);
RecipeOrder(CraftRecipeSort.CraftableFirst,1,2,3,0,5,4);
RecipeOrder(CraftRecipeSort.Name|CraftRecipeSort.Type,1,3,5,2,0,4);
RecipeOrder(CraftRecipeSort.Name|CraftRecipeSort.Type|CraftRecipeSort.Level,5,2,1,3,0,4);
RecipeOrder(CraftRecipeSort.Name|CraftRecipeSort.Type|CraftRecipeSort.Level|CraftRecipeSort.CraftableFirst,2,1,3,5,0,4);
for(int flags=0;flags<16;flags++)
{
    var permutation=CraftRecipeOrder.Order(recipeSortKeys,(CraftRecipeSort)flags);
    Check(permutation.OrderBy(i=>i).SequenceEqual(Enumerable.Range(0,recipeSortKeys.Length)),"Recipe rows not lost/duplicated");
    Check(permutation.SequenceEqual(CraftRecipeOrder.Order(recipeSortKeys,(CraftRecipeSort)flags)),"Deterministic recipe order");
}
Check(CraftRecipeOrder.Order(Array.Empty<CraftRecipeSortKey>(),CraftRecipeSort.Name).Length==0,"No recipe results");
Console.WriteLine("Recipe sorting tests passed.");

// The unfiltered list must be rebuilt exactly once after the header has
// reserved its space, even with no typing or changes in station recipes.
var craftRefresh=new CraftRefreshState();
Check(craftRefresh.Enter(false,200,false),"First open requests native refresh");
Check(craftRefresh.Initializing && !craftRefresh.Ready(true,200),"Wait for opening-frame layout");
Check(!craftRefresh.Ready(false,201),"Do not interrupt crafting/dragging");
Check(craftRefresh.Ready(true,202),"Refresh empty search after opening");
craftRefresh.Complete();
Check(!craftRefresh.Ready(true,203) && !craftRefresh.Enter(false,203,false),"No perpetual rebuild in same context");
craftRefresh.QueryChanged(true);
Check(craftRefresh.Ready(true,203),"Search changes refresh immediately after initialization");
craftRefresh.Complete();
Check(craftRefresh.Enter(true,204,true),"Station change requests rebuild even with prior query");
Check(!craftRefresh.Ready(true,204) && craftRefresh.Ready(true,205),"Station change waits for layout");
craftRefresh.Complete();
craftRefresh.Close(true);
Check(craftRefresh.NeedsNativeRestore && !craftRefresh.Ready(true,206),"Close keeps unfilter request but never refreshes hidden inventory");
Check(craftRefresh.Enter(false,207,false),"Reopen same station still refreshes");
Check(craftRefresh.Ready(true,208),"Reopen unfiltered recipes");
craftRefresh.Complete();
craftRefresh.Close(false);
Check(!craftRefresh.NeedsNativeRestore,"Closing an empty search does not require vanilla restore");
Check(craftRefresh.Enter(false,209,false),"Open again");
craftRefresh.Close(false);
Check(!craftRefresh.Initializing && !craftRefresh.NeedsNativeRestore && !craftRefresh.Ready(true,210),"Close before first refresh cancels initialization");
craftRefresh.Enter(false,211,false);
craftRefresh.QueryChanged(true);
Check(!craftRefresh.Ready(true,211) && craftRefresh.Ready(true,212),"Coalesce first query with opening refresh");
craftRefresh.Reset();
Check(!craftRefresh.Ready(true,213) && !craftRefresh.NeedsNativeRestore,"Disposal clears all pending requests");
Console.WriteLine("Recipe opening and search refresh lifecycle tests passed.");

// Recipe filters use positive OR/AND selection and retain all source recipes
// until the player explicitly chooses a dimension.
var recipeFilters=new CraftFilterSelection();
var axeFacet=new CraftFilterFacet(CraftFilterBiome.Swamp,CraftFilterGroup.Weapons,"Axes",true);
var swordFacet=new CraftFilterFacet(CraftFilterBiome.Swamp,CraftFilterGroup.Weapons,"Swords");
var armorFacet=new CraftFilterFacet(CraftFilterBiome.Mountains,CraftFilterGroup.Armor,"Chest");
var unknownFacet=new CraftFilterFacet(CraftFilterBiome.Unknown,CraftFilterGroup.Materials,"Materials");
Check(recipeFilters.Matches(axeFacet)&&recipeFilters.Matches(unknownFacet),"No filters means all recipes");
recipeFilters.ToggleGroup(CraftFilterGroup.Tools);
Check(recipeFilters.Matches(axeFacet)&&!recipeFilters.Matches(swordFacet),"Woodcutting axes may match tools");
recipeFilters.ToggleGroup(CraftFilterGroup.Armor);
Check(recipeFilters.Matches(armorFacet)&&recipeFilters.Matches(axeFacet),"Category OR");
recipeFilters.ToggleBiome(CraftFilterBiome.Swamp);
Check(recipeFilters.Matches(axeFacet)&&!recipeFilters.Matches(armorFacet),"Category AND biome");
recipeFilters.ToggleBiome(CraftFilterBiome.Mountains);
Check(recipeFilters.Matches(armorFacet),"Biome OR");
recipeFilters.Clear();
recipeFilters.ToggleGroup(CraftFilterGroup.Weapons);
recipeFilters.ToggleSub(CraftFilterGroup.Weapons,"Axes",new[]{"Axes","Swords"});
Check(!recipeFilters.Matches(axeFacet)&&recipeFilters.Matches(swordFacet),"Subcategory narrows entire group");
recipeFilters.ToggleSub(CraftFilterGroup.Weapons,"Swords",new[]{"Axes","Swords"});
Check(!recipeFilters.Active && recipeFilters.Matches(unknownFacet),"Last filter removed restores all");
recipeFilters.ToggleSub(CraftFilterGroup.Weapons,"Axes",new[]{"Axes","Swords"});
Check(recipeFilters.Matches(axeFacet)&&!recipeFilters.Matches(swordFacet),"Select only one subtype");
recipeFilters.Clear();
recipeFilters.ToggleBiome(CraftFilterBiome.Unknown);
Check(recipeFilters.Matches(unknownFacet)&&!recipeFilters.Matches(axeFacet),"Unknown biome explicitly selectable");
var facetOptions=new CraftFilterOptions();
facetOptions.Add(axeFacet);facetOptions.Add(swordFacet);facetOptions.Add(armorFacet);
Check(facetOptions.Groups.Contains(CraftFilterGroup.Tools)&&facetOptions.Subs(CraftFilterGroup.Weapons).SequenceEqual(new[]{"Axes","Swords"}),"Options from full native input include secondary group");
Check(CraftFilterFacts.Mode("$piece_meadcauldron")==CraftFilterMode.Mead && CraftFilterFacts.Mode("$piece_preptable")==CraftFilterMode.Food && CraftFilterFacts.Mode("$piece_cauldron")==CraftFilterMode.Food,"Station mode");
Check(CraftFilterFacts.Food(90,30,0)==CraftFilterGroup.FoodHealth && CraftFilterFacts.Food(20,25,0)==CraftFilterGroup.FoodBalanced && CraftFilterFacts.Food(25,25,100)==CraftFilterGroup.FoodEitr,"Food type fallback");
using(var factsStream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("ValheimInventory.RecipeFacts"))
using(var factsReader=new System.IO.StreamReader(factsStream))
{
    var recipeFacts=CraftFilterFacts.Parse(factsReader);
    Check(recipeFacts.Count>=900,"Bundled classification data parsed");
    Check(recipeFacts["SwordIron"].Biome==CraftFilterBiome.Swamp && recipeFacts["OatMilk"].Biome==CraftFilterBiome.DeepNorth,"Known iron and north recipes");
    Check(CraftFilterFacts.MeadCategory(recipeFacts["MeadEitrMinor"].Category)==CraftFilterGroup.MeadEitr,"Mead data");
}
// Configuration roundtrip: keep entire groups distinct from selected
// subcategories and preserve Unicode/delimiters in modded metadata.
var savedFilters=new CraftFilterSelection();
savedFilters.ToggleGroup(CraftFilterGroup.Armor);
savedFilters.ToggleSub(CraftFilterGroup.Weapons,"Axes",new[]{"Axes","Swords"});
savedFilters.ToggleSub(CraftFilterGroup.Weapons,"Мод: | , ; %",new[]{"Axes","Мод: | , ; %"});
savedFilters.ToggleBiome(CraftFilterBiome.Swamp);
savedFilters.ToggleBiome(CraftFilterBiome.Unknown);
string forgeFilters=savedFilters.Serialize();
var loadedFilters=new CraftFilterSelection();
Check(loadedFilters.Restore(forgeFilters),"Valid filter configuration");
Check(loadedFilters.Serialize()==forgeFilters && loadedFilters.WholeGroup(CraftFilterGroup.Armor),"Deterministic full/partial groups");
Check(loadedFilters.HasSub(CraftFilterGroup.Weapons,"Мод: | , ; %") && !loadedFilters.HasSub(CraftFilterGroup.Weapons,"Swords"),"Escaped subcategory roundtrip");
Check(loadedFilters.HasBiome(CraftFilterBiome.Unknown) && loadedFilters.HasBiome(CraftFilterBiome.Swamp),"Biome roundtrip");
loadedFilters.Clear();
loadedFilters.ToggleGroup(CraftFilterGroup.FoodEitr);
string cookingFilters=loadedFilters.Serialize();
Check(loadedFilters.Restore(forgeFilters)&&!loadedFilters.HasGroup(CraftFilterGroup.FoodEitr),"Station preferences do not merge");
Check(loadedFilters.Restore(cookingFilters)&&!loadedFilters.HasGroup(CraftFilterGroup.Armor)&&!loadedFilters.HasBiome(CraftFilterBiome.Swamp),"Switch station restores independent filters");
Check(!loadedFilters.Restore("v1|Weapons:Axes;Invalid|Swamp")&&!loadedFilters.Active,"Malformed configuration cannot apply partial filters");
Check(!loadedFilters.Restore("v2|Weapons|Swamp")&&!loadedFilters.Active,"Unsupported version safely unfiltered");
Check(loadedFilters.Restore("")&&!loadedFilters.Active&&loadedFilters.Serialize()=="","Reset persists unfiltered state");
Console.WriteLine("Recipe filter selection and data tests passed.");
// Favorite identity and filtering are independent of localization,
 // ordering, selected item instances, and the original native recipe list.
var singleBronze=CraftFavorites.Key("Recipe_Bronze","Bronze",1);
var batchBronze=CraftFavorites.Key("Recipe_Bronze","Bronze",5);
var moddedFavorite=CraftFavorites.Key("Мод|рецепт,%","Предмет:|,",2);
Check(singleBronze!=batchBronze&&singleBronze==CraftFavorites.Key("Recipe_Bronze(Clone)","Bronze(Clone)",1),"Recipe batch variants and stable cloned prefab identities");
Check(CraftFavorites.Key("Recipe",null,1)==null&&CraftFavorites.Key("Recipe","Bronze",0)==null,"Invalid recipe identity");
var favoriteSet=new CraftFavorites();
Check(!favoriteSet.Toggle(null)&&favoriteSet.Toggle(singleBronze)&&favoriteSet.Toggle(moddedFavorite),"Add valid favorites");
Check(favoriteSet.Contains(singleBronze)&&!favoriteSet.Contains(batchBronze)&&favoriteSet.Count==2,"Favorite exact batch, not all item recipes");
string favoriteSnapshot=favoriteSet.Serialize();
var favoriteRestored=new CraftFavorites();
Check(favoriteRestored.Restore(favoriteSnapshot)&&favoriteRestored.Serialize()==favoriteSnapshot&&favoriteRestored.Contains(moddedFavorite),"Persist favorites and escaped non-ASCII modded IDs");
var favoriteNative=new List<string>{batchBronze,singleBronze,moddedFavorite,null};
Check(ReferenceEquals(CraftFavorites.Filter(favoriteNative,false,favoriteRestored,k=>k),favoriteNative),"Inactive favorite filter preserves native list");
var favoriteView=CraftFavorites.Filter(favoriteNative,true,favoriteRestored,k=>k);
Check(favoriteView.SequenceEqual(new[]{singleBronze,moddedFavorite})&&favoriteNative.Count==4,"Favorites filter copies native input in existing order");
favoriteRestored.Toggle(singleBronze);
Check(CraftFavorites.Filter(favoriteNative,true,favoriteRestored,k=>k).SequenceEqual(new[]{moddedFavorite}),"Removing favorite immediately changes filtered results");
Check(!favoriteRestored.Restore("v1|"+Uri.EscapeDataString(singleBronze)+",invalid")&&favoriteRestored.Count==0,"Malformed favorites never partially restored");
Check(!favoriteRestored.Restore("v2|anything")&&favoriteRestored.Count==0,"Unknown favorite schema safely ignored");
Check(favoriteRestored.Restore("")&&favoriteRestored.Serialize()==""&&CraftFavorites.Filter(favoriteNative,true,favoriteRestored,k=>k).Count==0,"No favorites produces an empty filtered view");
Console.WriteLine("Recipe favorite tests passed.");


var plans=new CraftPins();
var arrowsKey=CraftFavorites.Key("Recipe_Arrows","ArrowWood",20);
Check(!plans.Toggle("invalid","bad")&&plans.Toggle(arrowsKey,"$item_arrowwood"),"Valid plan identity");
Check(plans.Find(arrowsKey).Quantity==20&&plans.Find(arrowsKey).Operations==1,"Default one batch");
Check(plans.SetQuantity(arrowsKey,41)&&plans.Find(arrowsKey).Quantity==60&&plans.Find(arrowsKey).Operations==3,"Round output quantity to batch");
Check(plans.SetOperations(arrowsKey,2)&&plans.Find(arrowsKey).Quantity==40,"Adjust one batch");
Check(plans.SetQuantity(arrowsKey,0)&&plans.Find(arrowsKey).Quantity==20,"Clamp to one batch");
Check(plans.SetQuantity(arrowsKey,long.MaxValue)&&plans.Find(arrowsKey).Operations==9999,"Bound large input");
Check(plans.Toggle(moddedFavorite,"Мод: | , %")&&plans.Toggle(batchBronze,"$item_bronze"),"Multiple distinct plans");
var pinSnapshot=plans.Serialize();
var loadedPins=new CraftPins();
Check(loadedPins.Restore(pinSnapshot)&&loadedPins.Serialize()==pinSnapshot,"Persist plans and escaped names in insertion order");
Check(loadedPins.Items.Select(p=>p.Key).SequenceEqual(new[]{arrowsKey,moddedFavorite,batchBronze}),"Pin order retained");
Check(!loadedPins.Restore(pinSnapshot+",bad")&&loadedPins.Serialize()==pinSnapshot,"Malformed data never partially changes active list");
Check(loadedPins.Remove(moddedFavorite)&&loadedPins.Toggle(arrowsKey,"")&&loadedPins.Items.Count==1,"Remove and toggle independently");
Check(loadedPins.Restore("")&&loadedPins.Items.Count==0,"Clear active plans");
var giantBatch=CraftFavorites.Key("Giant","Giant",int.MaxValue);
Check(loadedPins.Toggle(giantBatch,"Giant")&&!loadedPins.SetOperations(giantBatch,long.MaxValue)&&loadedPins.Find(giantBatch).Quantity==int.MaxValue,"No quantity overflow");
Check(favoriteSet.Contains(moddedFavorite)&&!favoriteSet.Contains(batchBronze),"Pins do not alter favorites");
Console.WriteLine("Active recipe plan tests passed.");

var progressPins=new CraftPins();
Check(progressPins.Toggle(arrowsKey,"Arrows")&&progressPins.SetQuantity(arrowsKey,60),"Plan three batches");
Check(CraftDeliveryPolicy.DeliveredQuantity(0,20,20,true,true)==0,"No delivery never advances");
Check(CraftDeliveryPolicy.DeliveredQuantity(19,20,39,false,true)==0,"Throwing craft never advances");
Check(CraftDeliveryPolicy.DeliveredQuantity(20,20,40,true,false)==0,"Upgrade never advances creation plan");
Check(CraftDeliveryPolicy.DeliveredQuantity(20,20,40,true,true)==20&&CraftDeliveryPolicy.DeliveredQuantity(100,20,120,true,true)==100,"Count actual delivery; never double count the net inventory increase");
Check(CraftDeliveryPolicy.DeliveredQuantity(0,20,30,true,true)==10&&CraftDeliveryPolicy.DeliveredQuantity(4,20,30,true,true)==10,"Direct stack growth supplements observed AddItem delivery without double counting");
Check(CraftDeliveryPolicy.DeliveredQuantity(10,20,24,true,true)==10&&CraftDeliveryPolicy.DeliveredQuantity(0,20,18,true,true)==0,"Observed delivery remains valid when inventory also consumes items; no negative progress");
Check(!progressPins.Complete(singleBronze,1)&&!progressPins.Complete(arrowsKey,0),"No unrelated or zero progress");
Check(progressPins.Complete(arrowsKey,1)&&progressPins.Find(arrowsKey).Quantity==40,"One operation reduces by output batch");
var afterCraft=new CraftPins();
Check(afterCraft.Restore(progressPins.Serialize())&&afterCraft.Find(arrowsKey).Quantity==40,"Remaining quantity persists");
Check(afterCraft.Complete(arrowsKey,2)&&afterCraft.Find(arrowsKey)==null&&afterCraft.Serialize()=="","Completed pin automatically removed");
Check(!afterCraft.Complete(arrowsKey,1),"Completed plan cannot be decremented twice");
var pancakeKey=CraftFavorites.Key("Recipe_Pancake","Pancake",2);
var pancakes=new CraftPins();
Check(pancakes.Toggle(pancakeKey,"Pancakes")&&pancakes.SetQuantity(pancakeKey,10)&&pancakes.Find(pancakeKey).Operations==5,"Plan ten pancakes as five batches of two");
string pancakeTarget=pancakes.Serialize();
Check(pancakeTarget.StartsWith("v1|",StringComparison.Ordinal),"Whole batch targets retain compatible storage");
Check(pancakes.CompleteQuantity(pancakeKey,CraftDeliveryPolicy.DeliveredQuantity(10,12,22,true,true))&&pancakes.Find(pancakeKey)==null,"Shift x5 delivers ten pancakes and completes target");
Check(pancakes.Restore(pancakeTarget)&&pancakes.CompleteQuantity(pancakeKey,2)&&pancakes.Find(pancakeKey).Quantity==8,"Single x2 craft leaves eight");
Check(pancakes.Restore(pancakeTarget)&&pancakes.CompleteQuantity(pancakeKey,5)&&pancakes.Find(pancakeKey).Quantity==5&&pancakes.Find(pancakeKey).Operations==3,"Five actual items leave five and three full batches");
Check(pancakes.CompleteQuantity(pancakeKey,5)&&pancakes.Find(pancakeKey)==null,"Two actual five-item deliveries complete ten");
Check(pancakes.Restore(pancakeTarget)&&pancakes.CompleteQuantity(pancakeKey,3)&&pancakes.Find(pancakeKey).Quantity==7&&pancakes.Find(pancakeKey).Operations==4,"Bonus item reduces exact count; materials require four batches");
var bonusTotals=new CraftMaterialTotals();
bonusTotals.Add("flour",3,pancakes.Find(pancakeKey).Operations);
Check(bonusTotals.Required["flour"]==12,"Materials round remaining units up to full craft batches");
string oddPancakes=pancakes.Serialize();
Check(oddPancakes.StartsWith("v2|",StringComparison.Ordinal)&&pancakes.Restore(oddPancakes)&&pancakes.Find(pancakeKey).Quantity==7,"Partial batch quantities survive restart");
Check(!pancakes.SetQuantity(pancakeKey,7)&&pancakes.Adjust(pancakeKey,1)&&pancakes.Find(pancakeKey).Quantity==9&&pancakes.Adjust(pancakeKey,-1)&&pancakes.Find(pancakeKey).Quantity==7,"Quantity editor and batch buttons preserve exact remaining units");
var oddSets=new CraftPinSets();
Check(oddSets.Create("Pancakes",oddPancakes)&&pancakes.ApplySnapshot(oddSets.Items[0].Snapshot,true)&&pancakes.Find(pancakeKey).Quantity==14&&pancakes.Find(pancakeKey).Operations==7,"Adding partial sets merges output units, not rounded operations");
var restoredOddSets=new CraftPinSets();
Check(restoredOddSets.Restore(oddSets.Serialize())&&pancakes.ApplySnapshot(restoredOddSets.Items[0].Snapshot,false)&&pancakes.Find(pancakeKey).Quantity==7,"Partial saved set restores exact count");
Check(pancakes.CompleteQuantity(pancakeKey,long.MaxValue)&&pancakes.Find(pancakeKey)==null,"Excess delivery clears pin safely");
var totals=new CraftMaterialTotals();
totals.Add("$item_wood",8,3);
totals.Add("$item_wood",2,4);
totals.Add("$item_stone",4,2);
totals.Add("$item_wood",0,10);
totals.Add("",9,10);
totals.Add("$item_stone",9,0);
Check(totals.Required.Count==2&&totals.Required["$item_wood"]==32&&totals.Required["$item_stone"]==8,"Aggregate shared ingredients by operations, not output quantity");
Check(CraftMaterialTotals.Missing(32,12)==20&&CraftMaterialTotals.Missing(8,10)==0&&CraftMaterialTotals.Missing(10,-1)==10,"Missing quantity never negative");
var hugeTotals=new CraftMaterialTotals();
for(int n=0;n<3;n++)hugeTotals.Add("huge",int.MaxValue,int.MaxValue);
Check(hugeTotals.Required["huge"]==long.MaxValue,"Material totals saturate rather than overflow");
Console.WriteLine("Recipe material totals and progress tests passed.");

// Pin editor must not cover an active native action or inventory frame.
var recipeDockScreen=new CraftPinDock.Area(0,0,2048,1152);
var dockStation=new CraftPinDock.Area(1386,202,630,716);
var dockInventory=new CraftPinDock.Area(40,10,936,505);
var dockCharacter=new CraftPinDock.Area(1386,32,630,159);
var dockRepair=new CraftPinDock.Area(1324,348,70,68);
var dockOccupied=new[]{dockStation,dockInventory,dockCharacter,dockRepair};
Check(CraftPinDock.TryPlace(recipeDockScreen,dockStation,dockOccupied,default,Array.Empty<CraftPinDock.Area>(),out var pinDock),"Pin editor finds external gap");
Check(!pinDock.InDescription&&pinDock.Capacity==5&&pinDock.Bounds.Width==324&&pinDock.Bounds.Right<=dockStation.X,"Prefer full-size external dock on left of station");
Check(dockOccupied.All(r=>!pinDock.Bounds.Overlaps(r,CraftPinDock.Gap))&&recipeDockScreen.Contains(pinDock.Bounds),"External editor never covers repair, station, inventory or character window");
var dockChest=new CraftPinDock.Area(40,516,926,457);
var dockSort=new CraftPinDock.Area(968,510,37,190);
var withChest=dockOccupied.Concat(new[]{dockChest,dockSort}).ToArray();
Check(CraftPinDock.TryPlace(recipeDockScreen,dockStation,withChest,default,Array.Empty<CraftPinDock.Area>(),out var recipeChestDock)&&withChest.All(r=>!recipeChestDock.Bounds.Overlaps(r,CraftPinDock.Gap)),"Dock avoids chest and detached sort toolbar");
var tightScreen=new CraftPinDock.Area(0,0,1200,760);
var tightStation=new CraftPinDock.Area(600,0,600,760);
var tightBag=new CraftPinDock.Area(0,0,600,760);
var tightDesc=new CraftPinDock.Area(810,200,375,220);
var tightCraft=new CraftPinDock.Area(810,650,375,60);
Check(CraftPinDock.TryPlace(tightScreen,tightStation,new[]{tightBag,tightStation},tightDesc,new[]{tightBag,tightCraft},out var fallbackDock)&&fallbackDock.InDescription&&tightDesc.Contains(fallbackDock.Bounds)&&!fallbackDock.Bounds.Overlaps(tightCraft,CraftPinDock.Gap),"Small-screen fallback is restricted to the safe description above craft");
Check(!CraftPinDock.TryPlace(tightScreen,tightStation,new[]{tightBag,tightStation},default,new[]{tightBag,tightCraft},out _),"No unsafe overlay if no free space exists");
for(int c=1;c<=5;c++)
{
    float maxH=CraftPinDock.ReservedHeight(c);
    Check(maxH>=2*CraftPinDock.Pad+CraftPinDock.Head+CraftPinDock.Foot+c*CraftPinDock.RowHeight,"Reserve recipe page height");
    foreach(bool note in new[]{false,true})
        Check(maxH>=2*CraftPinDock.Pad+CraftPinDock.Head+CraftPinDock.Foot+CraftPinDock.MaterialHead+CraftPinDock.MaterialCapacity(c,note)*CraftPinDock.MaterialRowHeight+(note?CraftPinDock.NoteHeight:0),"Reserve largest material page height");
}
Console.WriteLine("Recipe pin docking geometry tests passed.");

// Named sets snapshot targets rather than retaining live mutable Pin objects.
var namedSource=new CraftPins();
Check(namedSource.Toggle(arrowsKey,"$item_arrowwood")&&namedSource.SetQuantity(arrowsKey,60),"Prepare named set arrows");
Check(namedSource.Toggle(batchBronze,"$item_bronze")&&namedSource.SetQuantity(batchBronze,10),"Prepare named set bronze");
var namedSets=new CraftPinSets();
string namedTarget=namedSource.Serialize();
Check(namedSets.Create("  Еда: север, маг | 🍲  ",namedTarget),"Save named set with escaped Unicode");
var namedEntry=namedSets.Items[0];
Check(namedEntry.Name=="Еда: север, маг | 🍲"&&namedEntry.Count==2,"Trim set name and count distinct recipes");
Check(!namedSets.Create("еда: север, маг | 🍲",namedTarget)&&!namedSets.Create(" ",namedTarget)&&!namedSets.Create("Empty",""),"Reject duplicate, empty name and empty plan");
Check(!namedSets.Create("too"+Environment.NewLine+"long",namedTarget)&&!namedSets.Create(new string('x',65),namedTarget),"Reject invalid names");
Check(namedSource.Complete(arrowsKey,1)&&namedSource.Remove(batchBronze)&&namedEntry.Snapshot==namedTarget,"Active progress and deletion do not modify saved target");
Check(namedSource.ApplySnapshot(namedEntry.Snapshot,true)&&namedSource.Find(arrowsKey).Quantity==100&&namedSource.Find(batchBronze).Quantity==10,"Add merges operation counts and appends missing recipe");
Check(namedSource.ApplySnapshot(namedEntry.Snapshot,false)&&namedSource.Find(arrowsKey).Quantity==60&&namedSource.Find(batchBronze).Quantity==10,"Replace restores saved target");
Check(namedSource.Complete(arrowsKey,3)&&namedSource.ApplySnapshot(namedEntry.Snapshot,false)&&namedSource.Find(arrowsKey).Quantity==60,"Repeat a completed saved plan");
Check(namedSource.SetOperations(arrowsKey,9999),"Prepare merge overflow");
string namedBeforeOverflow=namedSource.Serialize();
Check(!namedSource.ApplySnapshot(namedEntry.Snapshot,true)&&namedSource.Serialize()==namedBeforeOverflow,"Merge overflow rejects whole change");
Check(!namedSource.ApplySnapshot("malformed",false)&&namedSource.Serialize()==namedBeforeOverflow,"Malformed activation leaves active list unchanged");
Check(namedSets.Create("Медовуха",namedTarget)&&!namedSets.Rename(namedEntry.Id,"медовуха"),"Reject rename to another set");
Check(namedSets.Rename(namedEntry.Id,"Еда для мага")&&namedSets.Find(namedEntry.Id).Snapshot==namedTarget,"Rename retains stable identity and exact targets");
string namedSaved=namedSets.Serialize();
var namedRestored=new CraftPinSets();
Check(namedRestored.Restore(namedSaved)&&namedRestored.Serialize()==namedSaved&&namedRestored.Find(namedEntry.Id).Name=="Еда для мага","Named set storage round trip");
Check(!namedRestored.Restore(namedSaved+",bad")&&namedRestored.Serialize()==namedSaved,"Invalid saved sets do not partially overwrite");
Check(namedRestored.Remove(namedEntry.Id)&&namedRestored.Items.Count==1&&namedSource.Serialize()==namedBeforeOverflow,"Deleting set never affects active plans");
Check(namedRestored.Restore("")&&namedRestored.Items.Count==0,"Clear saved sets");
for(int setCapacity=1;setCapacity<=5;setCapacity++)
{
    float setReserve=CraftPinDock.ReservedHeight(setCapacity)-2*CraftPinDock.Pad-CraftPinDock.Head-CraftPinDock.Foot;
    Check(setReserve>=setCapacity*CraftPinDock.SetRowHeight+CraftPinDock.SetSaveHeight&&setReserve>=CraftPinDock.SetDialogBody,"Dock reserves list, save action and confirmation area");
}
Console.WriteLine("Named recipe set snapshot and merge tests passed.");

var wallKey=CraftPins.BuildingKey("wood_wall");
var modPieceKey=CraftPins.BuildingKey("Мод:стена|%,");
Check(wallKey==CraftPins.BuildingKey("wood_wall(Clone)")&&CraftPins.BuildingPrefab(modPieceKey)=="Мод:стена|%,","Building identity uses exact escaped prefab and strips clone suffix");
Check(wallKey!=CraftFavorites.Key("@piece","wood_wall",1)&&CraftPins.BuildingPrefab(arrowsKey)==null,"Building key cannot collide with escaped crafting recipe");
Check(CraftPins.BuildingKey(null)==null&&CraftPins.BuildingKey("(Clone)")==null,"Invalid building keys rejected");
var construction=new CraftPins();
Check(!construction.Toggle("@piece|wood_wall|2","Bad")&&construction.Toggle(wallKey,"$piece_woodwall")&&construction.Find(wallKey).IsBuilding&&construction.Find(wallKey).Batch==1,"Construction starts with one piece and rejects other batch sizes");
Check(construction.SetQuantity(wallKey,3)&&construction.Toggle(arrowsKey,"Arrows")&&!construction.Find(arrowsKey).IsBuilding&&construction.Toggle(modPieceKey,"Mod"),"Mixed recipe and building plans");
string constructionSaved=construction.Serialize();
var constructionCopy=new CraftPins();
Check(constructionCopy.Restore(constructionSaved)&&constructionCopy.Find(wallKey).Quantity==3&&constructionCopy.Find(modPieceKey).IsBuilding,"Mixed plan round trip");
var constructionSets=new CraftPinSets();
Check(constructionSets.Create("Build and craft",constructionSaved)&&constructionCopy.Complete(wallKey,1)&&constructionCopy.Find(wallKey).Quantity==2,"A successful placement counts one piece");
Check(constructionSets.Items[0].Snapshot==constructionSaved&&constructionCopy.ApplySnapshot(constructionSaved,true)&&constructionCopy.Find(wallKey).Quantity==5&&constructionCopy.Find(arrowsKey).Quantity==40,"Mixed set snapshots and additive activation");
Check(constructionCopy.ApplySnapshot(constructionSaved,false)&&constructionCopy.Complete(wallKey,3)&&constructionCopy.Find(wallKey)==null&&constructionCopy.Find(arrowsKey).Quantity==20,"Completed building target removed independently of craft target");
var buildingMaterials=new CraftMaterialTotals();
buildingMaterials.Add("wood",2,3);
buildingMaterials.Add("wood",8,1);
Check(buildingMaterials.Required["wood"]==14,"Shared building and craft material needs sum by operation count");
Console.WriteLine("Building recipe identity, mixed sets and progress tests passed.");

var staffKey=CraftFavorites.Key("Recipe_Staff","StaffIce",1);
var staffUpgrade=CraftPins.UpgradeKey(staffKey);
var upgrades=new CraftPins();
Check(staffUpgrade!=staffKey&&staffUpgrade!=wallKey&&CraftPins.UpgradeKey(wallKey)==null&&CraftPins.UpgradeKey(staffUpgrade)==null,"Upgrade key is independent from creation and construction");
Check(!upgrades.ToggleUpgrade(staffKey,"Staff",4,4)&&!upgrades.ToggleUpgrade(staffKey,"Staff",0,4)&&!upgrades.ToggleUpgrade(staffKey,"Staff",1,int.MaxValue),"Reject impossible upgrade ranges");
Check(upgrades.ToggleUpgrade(staffKey,"Staff",2,4)&&upgrades.Find(staffUpgrade).IsUpgrade&&upgrades.Find(staffUpgrade).EditValue==3&&upgrades.Find(staffUpgrade).CurrentQuality==2,"Upgrade pin starts at next quality");
Check(upgrades.SetEditValue(staffUpgrade,4)&&upgrades.Find(staffUpgrade).TargetQuality==4&&upgrades.Find(staffUpgrade).Operations==2,"Set absolute target quality, not number of items");
Check(!upgrades.Adjust(staffUpgrade,1)&&upgrades.Adjust(staffUpgrade,-1)&&upgrades.Find(staffUpgrade).TargetQuality==3&&!upgrades.Adjust(staffUpgrade,-1),"Target buttons respect source and maximum quality");
Check(upgrades.SetEditValue(staffUpgrade,long.MaxValue)&&upgrades.Find(staffUpgrade).TargetQuality==4,"Clamp target quality to actual maximum");
Check(upgrades.Toggle(staffKey,"Staff")&&upgrades.Toggle(wallKey,"Wall")&&upgrades.Toggle(arrowsKey,"Arrows")&&upgrades.CompleteQuantity(arrowsKey,3),"Mixed creation, building, partial batch and upgrade goals");
string upgradeSnapshot=upgrades.Serialize();
Check(upgradeSnapshot.StartsWith("v3|",StringComparison.Ordinal),"New storage only when an upgrade is pinned");
var upgradedCopy=new CraftPins();
Check(upgradedCopy.Restore(upgradeSnapshot)&&upgradedCopy.Serialize()==upgradeSnapshot&&upgradedCopy.Find(staffUpgrade).RecipeKey==staffKey&&upgradedCopy.Find(arrowsKey).Quantity==17&&upgradedCopy.Find(wallKey).IsBuilding,"Mixed v3 plan roundtrip preserves exact quantities and quality bounds");
Check(!upgradedCopy.Restore("v3|"+Uri.EscapeDataString(staffUpgrade)+":Staff:2:2:4")&&upgradedCopy.Serialize()==upgradeSnapshot,"Reject zero-length/invalid level ranges without losing active plan");
Check(!upgradedCopy.Restore("v2|"+Uri.EscapeDataString(staffUpgrade)+":Staff:4:2:4")&&upgradedCopy.Serialize()==upgradeSnapshot,"Reject upgrade data under older quantity formats");
Check(!upgradedCopy.CompleteQuantity(staffUpgrade,1)&&!upgradedCopy.Complete(staffUpgrade,1)&&!upgradedCopy.AdvanceUpgrade(staffUpgrade,1,2)&&!upgradedCopy.AdvanceUpgrade(staffUpgrade,2,5),"Creation delivery or unrelated/invalid quality transition never advances upgrade");
var levelCosts=new Dictionary<int,int>{{1,99},{2,4},{3,7},{4,11}};
var upgradeMaterials=new CraftMaterialTotals();
foreach(int quality in upgradedCopy.Find(staffUpgrade).RequiredQualities())upgradeMaterials.Add("crystal",levelCosts[quality],1);
upgradeMaterials.Add("crystal",3,upgradedCopy.Find(wallKey).Operations);
Check(upgradeMaterials.Required["crystal"]==21,"2 to 4 totals the native costs of levels 3 and 4, not level 1 or a multiplier");
var sourceBeforeQualities=new Dictionary<int,long>{{2,1},{3,1},{4,1}};
var sourceAfterQualities=new Dictionary<int,long>{{3,2},{4,1}};
Check(UpgradeDeliveryPolicy.ConfirmedQuality(2,4,true,true,3,sourceBeforeQualities,sourceAfterQualities)==3,"An in-place successful upgrade advances");
Check(UpgradeDeliveryPolicy.ConfirmedQuality(2,4,true,false,2,sourceBeforeQualities,sourceAfterQualities)==3,"Native remove and replace advances on verified higher quality delivery");
Check(UpgradeDeliveryPolicy.ConfirmedQuality(2,4,false,false,2,sourceBeforeQualities,sourceAfterQualities)==0&&UpgradeDeliveryPolicy.ConfirmedQuality(2,4,true,true,2,sourceBeforeQualities,sourceAfterQualities)==0,"Failed, unchanged or cancelled upgrade never advances");
Check(UpgradeDeliveryPolicy.ConfirmedQuality(2,4,true,false,2,sourceBeforeQualities,new Dictionary<int,long>{{3,1},{4,1}})==0,"Existing higher quality items cannot be mistaken for delivered upgrade");
Check(UpgradeDeliveryPolicy.ConfirmedQuality(2,4,true,false,2,sourceBeforeQualities,new Dictionary<int,long>{{2,1},{3,2},{4,1}})==0,"The original quality must actually be consumed for replacement");
Check(UpgradeDeliveryPolicy.ConfirmedQuality(2,4,true,false,2,sourceBeforeQualities,new Dictionary<int,long>{{3,2},{4,2}})==0,"Ambiguous replacement is not counted");
Check(upgradedCopy.AdvanceUpgrade(staffUpgrade,2,3)&&upgradedCopy.Find(staffUpgrade).QualityRange=="3 → 4"&&upgradedCopy.Find(staffUpgrade).RequiredQualities().SequenceEqual(new[]{4})&&upgradedCopy.Find(staffKey).Quantity==1,"Successful upgrade retains target and drops only completed level costs; creation unaffected");
var remainingUpgradeCosts=new CraftMaterialTotals();
foreach(int quality in upgradedCopy.Find(staffUpgrade).RequiredQualities())remainingUpgradeCosts.Add("crystal",levelCosts[quality],1);
Check(remainingUpgradeCosts.Required["crystal"]==11,"After 2 to 3, only level 4 requirements remain");
var upgradeSets=new CraftPinSets();
Check(upgradeSets.Create("Upgrade goal",upgradeSnapshot),"Save upgrade alongside creation and buildings");
var restoredUpgradeSets=new CraftPinSets();
Check(restoredUpgradeSets.Restore(upgradeSets.Serialize())&&restoredUpgradeSets.Items[0].Snapshot==upgradeSnapshot,"Saved upgrade definition remains independent from active progress");
Check(upgradedCopy.ApplySnapshot(restoredUpgradeSets.Items[0].Snapshot,true)&&upgradedCopy.Find(staffUpgrade).CurrentQuality==3&&upgradedCopy.Find(staffUpgrade).TargetQuality==4&&upgradedCopy.Find(staffKey).Quantity==2,"Merge upgrades by highest target without resetting current progress; add ordinary quantities");
Check(upgradedCopy.AdvanceUpgrade(staffUpgrade,3,4)&&upgradedCopy.Find(staffUpgrade)==null&&upgradedCopy.Find(staffKey)!=null&&upgradedCopy.Serialize().StartsWith("v2|",StringComparison.Ordinal),"Complete only upgrade pin and return to existing quantity storage");
Check(upgradedCopy.ApplySnapshot(restoredUpgradeSets.Items[0].Snapshot,false)&&upgradedCopy.Find(staffUpgrade).CurrentQuality==2&&upgradedCopy.Find(staffUpgrade).TargetQuality==4,"Replace restores saved starting level and target");
var highGoal=new CraftPins();
Check(highGoal.ToggleUpgrade(staffKey,"Staff",2,5)&&highGoal.SetEditValue(staffUpgrade,5),"Prepare impossible merged target for active maximum");
string beforeImpossible=upgradedCopy.Serialize();
Check(!upgradedCopy.ApplySnapshot(highGoal.Serialize(),true)&&upgradedCopy.Serialize()==beforeImpossible,"Merge above active max rejects entire change");
Check(upgradedCopy.AdvanceUpgrade(staffUpgrade,2,4)&&upgradedCopy.Find(staffUpgrade)==null,"Confirmed quality jump can complete goal");
Console.WriteLine("Upgrade plans, quality-specific materials, delivery and mixed set tests passed.");

var trackerScreen=new CraftPinDock.Area(0,0,2048,1152);
var trackerMap=new CraftPinDock.Area(1690,30,330,255);
var trackerLegend=new CraftPinDock.Area(1690,290,330,90);
var trackerHud=new[]{trackerMap,trackerLegend,new CraftPinDock.Area(20,820,460,255),new CraftPinDock.Area(900,510,230,130)};
Check(RecipeTrackerLayout.TryPlace(trackerScreen,trackerHud,trackerMap,RecipeTrackerLayout.Context.Gameplay,8,0,out var trackerGame)&&trackerGame.Rows==8&&Math.Abs(trackerGame.Bounds.Right-trackerMap.Right)<.01f&&trackerGame.Bounds.Y>=trackerLegend.Bottom+RecipeTrackerLayout.Gap-.01f,"Gameplay tracker aligns to right edge of real map below legend");
var mapColumnBlocked=new CraftPinDock.Area(1600,520,448,632);
Check(RecipeTrackerLayout.TryPlace(trackerScreen,trackerHud.Concat(new[]{mapColumnBlocked}).ToArray(),trackerMap,RecipeTrackerLayout.Context.Gameplay,8,0,out var trackerReduced)&&trackerReduced.Rows<8&&Math.Abs(trackerReduced.Bounds.Right-trackerMap.Right)<.01f&&trackerReduced.Bounds.Y>=trackerLegend.Bottom+RecipeTrackerLayout.Gap-.01f,"Prefer fewer rows aligned beneath map before moving sideways");
var mapColumnFull=new CraftPinDock.Area(1600,280,448,872);
Check(RecipeTrackerLayout.TryPlace(trackerScreen,new[]{trackerMap,mapColumnFull},trackerMap,RecipeTrackerLayout.Context.Gameplay,8,0,out var trackerElsewhere)&&!trackerElsewhere.Bounds.Overlaps(mapColumnFull,RecipeTrackerLayout.Gap),"Use safe fallback if map column is completely blocked");
Check(RecipeTrackerLayout.TryPlace(trackerScreen,dockOccupied,dockStation,RecipeTrackerLayout.Context.Station,9,0,out var trackerStation)&&trackerStation.Bounds.Right<=dockStation.X&&dockOccupied.All(o=>!trackerStation.Bounds.Overlaps(o,RecipeTrackerLayout.Gap)),"Station tracker fits outside active windows");
Check(RecipeTrackerLayout.TryPlace(trackerScreen,withChest,dockStation,RecipeTrackerLayout.Context.Station,20,2,out var trackerChest)&&trackerChest.Rows<=RecipeTrackerLayout.MaxRows&&withChest.All(o=>!trackerChest.Bounds.Overlaps(o,RecipeTrackerLayout.Gap)),"Tracker with chest and omitted/overflow footers avoids windows");
var buildWindow=new CraftPinDock.Area(370,570,1250,520);
Check(RecipeTrackerLayout.TryPlace(trackerScreen,new[]{buildWindow,trackerMap},buildWindow,RecipeTrackerLayout.Context.Building,6,0,out var trackerBuild)&&!trackerBuild.Bounds.Overlaps(buildWindow,RecipeTrackerLayout.Gap),"Building tracker stays clear of actual construction menu");
var shortScreen=new CraftPinDock.Area(0,0,480,330);
Check(RecipeTrackerLayout.TryPlace(shortScreen,Array.Empty<CraftPinDock.Area>(),default,RecipeTrackerLayout.Context.Gameplay,30,1,out var trackerShort)&&trackerShort.Rows<RecipeTrackerLayout.MaxRows&&trackerShort.Bounds.Height==RecipeTrackerLayout.Height(trackerShort.Rows,30,1),"Short screens reduce row count and reserve both footer lines");
Check(!RecipeTrackerLayout.TryPlace(shortScreen,new[]{shortScreen},default,RecipeTrackerLayout.Context.Inventory,5,0,out _),"Occupied screen hides the HUD instead of overlaying interaction surfaces");
Console.WriteLine("Adaptive compact recipe HUD geometry tests passed.");

sealed class MockGrid { }
sealed class MockItem { }
struct MockPosition { public int X, Y; }
enum MockModifier { None }
sealed class MockInventoryGui
{
    public MockGrid Grid;
    public MockItem Item;
    public MockPosition Position;
    public void OnSelectedItem(MockGrid grid, MockItem item, MockPosition pos, MockModifier modifier) { }
    public void OnReleasedItem(MockGrid grid, MockItem item, MockPosition pos) { }
    public void LegacySelected(MockGrid grid, MockPosition pos, MockModifier modifier) { }
    public void OnRightClickItem(MockGrid grid, MockItem item, MockPosition pos)
    { Grid = grid; Item = item; Position = pos; }
    public void LegacyRightClick(MockGrid grid, MockItem item)
    { Grid = grid; Item = item; Position = new MockPosition { X = -1 }; }
}

sealed class PrivateChanged
{
    public int Calls;
    public bool First, Second;
    private void Changed(bool first = true, bool second = false)
    { Calls++; First = first; Second = second; }
}
sealed class LegacyChanged
{
    public int Calls;
    private void Changed() { Calls++; }
}
sealed class UnknownChanged
{
    private void Changed(bool first, bool second) { }
}


sealed class MergeMock
{
    public MergeShared m_shared=new MergeShared();
    public MergePrefab m_dropPrefab=new MergePrefab();
    public object m_unknown;
    public int m_stack,m_gridPos,m_quality=1,m_worldLevel,m_variant;
    public bool m_cheated;
    public float m_durability=100,m_lastAttackTime;
    public long m_crafterID;
    public string m_crafterName="";
    public Dictionary<string,string> m_customData=new Dictionary<string,string>();
}
sealed class MergeShared
{
    public string m_name="$item_wood";
    public bool m_useDurability;
}
sealed class MergePrefab
{
    public string Name="Wood";
}
