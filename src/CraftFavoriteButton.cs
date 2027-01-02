using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ValheimModCore;
using ValheimModCore.UI;

namespace ValheimInventory
{
    // Independent favorite and active plan actions in the selected title.
    internal sealed class CraftFavoriteButton : IDisposable
    {
        private readonly TMP_Text title;
        private readonly CraftSearchBar toolbar;
        private readonly CraftFavoritePreferences preferences;
        private readonly CraftPinPreferences pins;
        private readonly Func<Recipe> selection,creation;
        private readonly Func<ItemDrop.ItemData> upgrade;
        private readonly Action changed;
        private readonly Button button,pin;
        private readonly Image icon,pinIcon;
        private Vector4 originalMargin,appliedMargin;
        private bool reserved;
        private Recipe displayed;
        private string displayedKey,displayedPinKey;
        internal CraftFavoriteButton(TMP_Text title,CraftSearchBar toolbar,CraftFavoritePreferences preferences,CraftPinPreferences pins,Func<Recipe> selection,Func<Recipe> creation,Func<ItemDrop.ItemData> upgrade,Action changed)
        {
            this.title=title;this.toolbar=toolbar;this.preferences=preferences;this.pins=pins;
            this.selection=selection;this.creation=creation;this.upgrade=upgrade;this.changed=changed;
            button=Make("ValheimInventory.RecipeFavorite",Toggle,Help,out icon);
            pin=Make("ValheimInventory.RecipePin",TogglePin,PinHelp,out pinIcon);
        }
        private Button Make(string name,Action action,Func<string> help,out Image glyph)
        {
            var b=ModCore.UI.Button(title.rectTransform,"",()=>action());
            b.gameObject.name=name;
            var rect=(RectTransform)b.transform;
            var nav=b.navigation;nav.mode=Navigation.Mode.None;b.navigation=nav;
            glyph=Ui.Node(rect,"Lucide").gameObject.AddComponent<Image>();
            glyph.preserveAspect=true;glyph.raycastTarget=false;
            b.gameObject.AddComponent<SortButtonHover>().Changed=on=>toolbar.FilterHover(rect,help,on);
            b.gameObject.SetActive(false);return b;
        }
        private string Help()=>displayed!=null&&preferences.Contains(displayed)
            ?ModCore.Translate("Remove from favorites","Убрать из избранного","Aus Favoriten entfernen")
            :ModCore.Translate("Add to favorites","В избранное","Zu Favoriten hinzufügen");
        private string PinHelp()
        {
            var active=pins.Pins.Find(displayedPinKey);
            if(active!=null)return active.IsUpgrade
                ?ModCore.Translate("Unpin upgrade","Открепить улучшение","Verbesserung lösen")+" ("+active.QualityRange+")"
                :ModCore.Translate("Unpin recipe","Открепить рецепт","Rezept lösen");
            if(displayedPinKey==CraftPins.UpgradeKey(displayedKey))
                return ModCore.Translate("Pin upgrade (choose target level in recipe list)","Закрепить улучшение (целевой уровень в списке рецептов)","Verbesserung anheften (Zielstufe in Rezeptliste wählen)");
            return ModCore.Translate("Pin recipe (one batch)","Закрепить рецепт (одна партия)","Rezept anheften (eine Herstellung)");
        }
        private bool CanEdit(Button b)=>b.interactable&&InventoryGui.IsVisible()&&InventorySorter.CanEditInventory(Player.m_localPlayer);
        private void Toggle()
        {
            if(!CanEdit(button))return;
            var recipe=selection();
            if(recipe==null||CraftFavoritePreferences.Key(recipe)!=displayedKey)return;
            if(preferences.Toggle(recipe))changed();
        }
        private void TogglePin()
        {
            if(!CanEdit(pin))return;
            var recipe=creation();
            if(recipe!=null&&CraftFavoritePreferences.Key(recipe)==displayedPinKey){pins.Toggle(recipe);return;}
            recipe=selection();var item=upgrade();
            if(!NativeUpgradePlans.Pinnable(recipe,item)||
                CraftPins.UpgradeKey(CraftFavoritePreferences.Key(recipe))!=displayedPinKey||
                !(Player.m_localPlayer?.GetInventory()?.GetAllItems()?.Contains(item)??false))return;
            pins.ToggleUpgrade(recipe,item);
        }
        private void ReleaseMargin()
        {
            if(reserved&&title!=null&&title.margin==appliedMargin)title.margin=originalMargin;
            reserved=false;
        }
        private void Place(Button b,Image glyph,float x,float size)
        {
            Ui.Place((RectTransform)b.transform,new Vector2(1,1),new Vector2(1,1),x,-originalMargin.y,size,size);
            Ui.Place(glyph.rectTransform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),0,0,size-6,size-6);
            b.gameObject.SetActive(true);
        }
        internal void Update(bool enabled)
        {
            if(title==null||button==null)return;
            var recipe=selection();var created=creation();
            string key=CraftFavoritePreferences.Key(recipe),pinKey=CraftFavoritePreferences.Key(created);
            if(pinKey==null&&NativeUpgradePlans.Pinnable(recipe,upgrade()))pinKey=CraftPins.UpgradeKey(key);
            var bounds=title.rectTransform.rect;
            float size=Mathf.Min(22,bounds.height);
            bool visible=key!=null&&title.isActiveAndEnabled&&title.gameObject.activeInHierarchy&&
                !string.IsNullOrEmpty(title.text)&&size>=15&&bounds.width>=size+48;
            bool pinVisible=visible&&pinKey!=null&&bounds.width>=2*(size+4)+48;
            displayed=visible?recipe:null;
            displayedKey=visible?key:null;displayedPinKey=pinVisible?pinKey:null;
            if(!visible){button.gameObject.SetActive(false);pin.gameObject.SetActive(false);ReleaseMargin();return;}
            if(!reserved||title.margin!=appliedMargin){originalMargin=title.margin;reserved=true;}
            var next=originalMargin;next.z+=(pinVisible?2:1)*(size+4);
            if(title.margin!=next)title.margin=next;
            appliedMargin=next;
            Place(button,icon,-originalMargin.z,size);
            bool active=preferences.Contains(recipe);
            icon.sprite=toolbar.StarSprite(active);CraftSearchBar.FavoriteTint(button,icon,active,enabled);
            if(pinVisible)
            {
                Place(pin,pinIcon,-originalMargin.z-size-4,size);pinIcon.sprite=toolbar.IconSprite(SortIcons.PinIndex);
                CraftSearchBar.FavoriteTint(pin,pinIcon,pins.Pins.Find(displayedPinKey)!=null,enabled);
            }
            else pin.gameObject.SetActive(false);
        }
        public void Dispose()
        {
            if(button!=null){toolbar.FilterHover((RectTransform)button.transform,Help,false);EquipmentPreview.DestroyNode((RectTransform)button.transform);}
            if(pin!=null){toolbar.FilterHover((RectTransform)pin.transform,PinHelp,false);EquipmentPreview.DestroyNode((RectTransform)pin.transform);}
            ReleaseMargin();displayed=null;displayedKey=null;displayedPinKey=null;
        }
    }
}
