using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ValheimModCore;
using ValheimModCore.UI;

namespace ValheimInventory
{
    // One explicit favorite action in the selected recipe title. Reserve
    // text margin rather than shrinking/repositioning the native title rect,
    // so the existing filter toolbar's layout and restore stack stay intact.
    internal sealed class CraftFavoriteButton : IDisposable
    {
        private readonly TMP_Text title;
        private readonly CraftSearchBar toolbar;
        private readonly CraftFavoritePreferences preferences;
        private readonly Func<Recipe> selection;
        private readonly Action changed;
        private readonly Button button;
        private readonly Image icon;
        private readonly RectTransform rect;
        private Vector4 originalMargin,appliedMargin;
        private bool reserved;
        private Recipe displayed;
        private string displayedKey;
        internal CraftFavoriteButton(TMP_Text title,CraftSearchBar toolbar,CraftFavoritePreferences preferences,Func<Recipe> selection,Action changed)
        {
            this.title=title;this.toolbar=toolbar;this.preferences=preferences;this.selection=selection;this.changed=changed;
            button=ModCore.UI.Button(title.rectTransform,"",Toggle);
            button.gameObject.name="ValheimInventory.RecipeFavorite";
            rect=button.transform as RectTransform;
            var nav=button.navigation;nav.mode=Navigation.Mode.None;button.navigation=nav;
            icon=Ui.Node(rect,"Lucide").gameObject.AddComponent<Image>();
            icon.preserveAspect=true;icon.raycastTarget=false;
            var hover=button.gameObject.AddComponent<SortButtonHover>();
            hover.Changed=on=>toolbar.FilterHover(rect,Help,on);
            button.gameObject.SetActive(false);
        }
        private string Help()=>displayed!=null&&preferences.Contains(displayed)
            ?ModCore.Translate("Remove from favorites","Убрать из избранного","Aus Favoriten entfernen")
            :ModCore.Translate("Add to favorites","В избранное","Zu Favoriten hinzufügen");
        private void Toggle()
        {
            if(!button.interactable||!InventoryGui.IsVisible()||!InventorySorter.CanEditInventory(Player.m_localPlayer))return;
            // Do not toggle a stale selection if the native UI regenerated
            // rows or switched tabs between the last layout pass and click.
            var recipe=selection();
            if(recipe==null||CraftFavoritePreferences.Key(recipe)!=displayedKey)return;
            if(preferences.Toggle(recipe))changed();
        }
        private void ReleaseMargin()
        {
            if(reserved&&title!=null&&title.margin==appliedMargin)title.margin=originalMargin;
            reserved=false;
        }
        internal void Update(bool enabled)
        {
            if(title==null||rect==null)return;
            var recipe=selection();
            string key=CraftFavoritePreferences.Key(recipe);
            var bounds=title.rectTransform.rect;
            float size=Mathf.Min(22,bounds.height);
            bool visible=key!=null&&title.isActiveAndEnabled&&title.gameObject.activeInHierarchy&&
                !string.IsNullOrEmpty(title.text)&&size>=15&&bounds.width>=size+48;
            displayed=visible?recipe:null;
            displayedKey=visible?key:null;
            if(!visible){button.gameObject.SetActive(false);ReleaseMargin();return;}
            if(!reserved||title.margin!=appliedMargin)
            {originalMargin=title.margin;reserved=true;}
            var next=originalMargin;
            next.z+=size+4;
            if(title.margin!=next)title.margin=next;
            appliedMargin=next;
            Ui.Place(rect,new Vector2(1,1),new Vector2(1,1),-originalMargin.z,-originalMargin.y,size,size);
            Ui.Place(icon.rectTransform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),0,0,size-6,size-6);
            bool active=preferences.Contains(recipe);
            icon.sprite=toolbar.StarSprite(active);
            CraftSearchBar.FavoriteTint(button,icon,active,enabled);
            button.gameObject.SetActive(true);
        }
        public void Dispose()
        {
            if(rect!=null){toolbar.FilterHover(rect,Help,false);EquipmentPreview.DestroyNode(rect);}
            ReleaseMargin();displayed=null;displayedKey=null;
        }
    }
}
