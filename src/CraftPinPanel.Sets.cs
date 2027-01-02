using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ValheimModCore;
using ValheimModCore.UI;

namespace ValheimInventory
{
    internal sealed partial class CraftPinPanel
    {
        private enum SetDialog { None,Create,Rename,Activate,Delete }
        private SetDialog setDialog;
        private string setId,setDraft="",setSnapshot="",setError="";
        private TMP_InputField setNameField;
        private TMP_Text setErrorLabel;
        private Button saveCurrentButton;
        private readonly List<Button> setActions=new List<Button>();
        private void CaptureSetDraft()
        {
            if(setNameField!=null&&(setDialog==SetDialog.Create||setDialog==SetDialog.Rename))setDraft=setNameField.text;
        }
        private void ClearSetControls()
        {
            setNameField=null;setErrorLabel=null;saveCurrentButton=null;setActions.Clear();
        }
        private void ResetSetDialog()
        {
            setDialog=SetDialog.None;setId=null;setDraft="";setSnapshot="";setError="";
        }
        private Button SetTextButton(Transform parent,string label,float x,float y,float w,Action action,int iconIndex=-1)
        {
            var button=ModCore.UI.Button(parent,"",()=>action());
            button.gameObject.name=label;
            var nav=button.navigation;nav.mode=Navigation.Mode.None;button.navigation=nav;
            var rect=(RectTransform)button.transform;Place(rect,x,y,w,24);
            float start=4;
            if(iconIndex>=0)
            {
                var icon=Ui.Node(rect,"Lucide").gameObject.AddComponent<Image>();
                icon.sprite=toolbar.IconSprite(iconIndex);icon.color=ModCore.UI.C(Tone.Ink);
                icon.preserveAspect=true;icon.raycastTarget=false;Place(icon.rectTransform,6,4,16,16);
                start=26;
            }
            var text=Label(rect,label,start,0,w-start-4,24,TextAlignmentOptions.Center);
            text.enableAutoSizing=true;text.fontSizeMin=9;text.fontSizeMax=13;
            return button;
        }
        private TMP_Text SetCaption(Transform parent,string text,float x,float y,float w,float h,TextAlignmentOptions alignment=TextAlignmentOptions.MidlineLeft)
        {
            var label=Label(parent,text,x,y,w,h,alignment);
            label.enableAutoSizing=true;label.fontSizeMin=9;label.fontSizeMax=13;
            return label;
        }
        private void Hover(RectTransform parent,float x,float y,float w,float h,string hint)
        {
            var area=Ui.Node(parent,"Set label hover");Place(area,x,y,w,h);
            var image=area.gameObject.AddComponent<Image>();image.color=new Color(0,0,0,0);image.raycastTarget=true;
            area.gameObject.AddComponent<SortButtonHover>().Changed=on=>toolbar.FilterHover(area,()=>hint,on);
        }
        private string SetHelp(CraftPinSets.Entry entry)
        {
            var pins=new CraftPins();
            if(!pins.Restore(entry.Snapshot))return entry.Name;
            var lines=new List<string>{entry.Name};
            foreach(var pin in pins.Items.Take(6))
            {
                string name=LocalName(pin.Name);
                if(string.IsNullOrEmpty(name))name=pin.FallbackName;
                lines.Add(pin.IsUpgrade?name+" ("+T("Lvl. ","Ур. ","St. ")+pin.QualityRange+")":name+" × "+pin.Quantity);
            }
            if(pins.Items.Count>6)lines.Add("… +"+(pins.Items.Count-6));
            return string.Join(Environment.NewLine,lines);
        }
        private void BuildSets()
        {
            if(setDialog!=SetDialog.None){BuildSetDialog();return;}
            var visible=preferences.Sets.Items.Skip(page*capacity).Take(capacity).ToArray();
            float inner=width-2*Pad,top=Pad+Head;
            float listHeight=Math.Max(1,visible.Length)*CraftPinDock.SetRowHeight;
            float footer=top+listHeight+CraftPinDock.SetSaveHeight;
            panelHeight=footer+Foot+Pad;dock.Place(panel,placement,panelHeight);
            if(visible.Length==0)
            {
                var empty=Ui.Node(panel,"No recipe sets");Place(empty,Pad,top,inner,CraftPinDock.SetRowHeight);
                SetCaption(empty,T("No saved sets","Нет сохранённых наборов","Keine gespeicherten Sätze"),0,0,inner,CraftPinDock.SetRowHeight,TextAlignmentOptions.Center);
                rows.Add(new Row{Root=empty});
            }
            for(int i=0;i<visible.Length;i++)
            {
                var entry=visible[i];string id=entry.Id;
                var row=Ui.Node(panel,"Saved recipe set");
                Place(row,Pad,top+i*CraftPinDock.SetRowHeight,inner,CraftPinDock.SetRowHeight-2);
                float right=inner-24,rename=right-27,activate=rename-27,nameWidth=activate-5;
                SetCaption(row,entry.Name,0,0,nameWidth,19);
                var count=SetCaption(row,T("Recipes: ","Рецептов: ","Rezepte: ")+entry.Count,0,19,nameWidth,14);
                count.color=ModCore.UI.C(Tone.Muted);
                Hover(row,0,0,nameWidth,33,SetHelp(entry));
                setActions.Add(IconButton(row,"Activate set",SortIcons.PlayIndex,activate,5,24,()=>BeginActivate(id)));
                setActions.Add(IconButton(row,"Rename set",SortIcons.PencilIndex,rename,5,24,()=>BeginRename(id)));
                setActions.Add(IconButton(row,"Delete set",SortIcons.TrashIndex,right,5,24,()=>BeginDelete(id)));
                rows.Add(new Row{Root=row});
            }
            var saveRow=Ui.Node(panel,"Save recipe set");Place(saveRow,Pad,top+listHeight+3,inner,24);
            saveCurrentButton=SetTextButton(saveRow,T("Save current list","Сохранить текущий список","Aktuelle Liste speichern"),0,0,inner,BeginCreate,SortIcons.SaveIndex);
            rows.Add(new Row{Root=saveRow});
            PlaceFooter(footer);UpdatePageButtons(canEdit());UpdateSetControls(canEdit());
        }
        private void BeginCreate()
        {
            if(!Opened||!canEdit()||preferences.Pins.Items.Count==0)return;
            ResetSetDialog();setDialog=SetDialog.Create;
            // Capture the active target at the explicit save action. Naming
            // it does not accidentally incorporate subsequent craft progress.
            setSnapshot=preferences.Pins.Serialize();Rebuild();FocusSetName();
        }
        private void BeginRename(string id)
        {
            if(!Opened||!canEdit())return;
            var entry=preferences.Sets.Find(id);if(entry==null)return;
            ResetSetDialog();setDialog=SetDialog.Rename;setId=id;setDraft=entry.Name;
            Rebuild();FocusSetName();
        }
        private void BeginDelete(string id)
        {
            if(!Opened||!canEdit()||preferences.Sets.Find(id)==null)return;
            ResetSetDialog();setDialog=SetDialog.Delete;setId=id;Rebuild();
        }
        private void BeginActivate(string id)
        {
            if(!Opened||!canEdit()||preferences.Sets.Find(id)==null)return;
            ResetSetDialog();setDialog=SetDialog.Activate;setId=id;
            if(preferences.Pins.Items.Count==0&&preferences.ActivateSet(id,false))
            {FinishActivation();return;}
            if(preferences.Pins.Items.Count==0)setError=T("Could not activate set","Не удалось активировать набор","Satz konnte nicht aktiviert werden");
            Rebuild();
        }
        private void FocusSetName()
        {
            if(setNameField==null||!setNameField.interactable)return;
            setNameField.Select();setNameField.ActivateInputField();
        }
        private void CancelSetDialog(){ResetSetDialog();Rebuild();}
        private void HideSetFooter()
        {
            previous.gameObject.SetActive(false);next.gameObject.SetActive(false);pageLabel.gameObject.SetActive(false);
        }
        private void BuildSetDialog()
        {
            var entry=setDialog==SetDialog.Create?null:preferences.Sets.Find(setId);
            if(setDialog!=SetDialog.Create&&entry==null){ResetSetDialog();BuildSets();return;}
            float inner=width-2*Pad,body=CraftPinDock.SetDialogBody;
            panelHeight=2*Pad+Head+body+Foot;dock.Place(panel,placement,panelHeight);
            HideSetFooter();
            var content=Ui.Node(panel,"Recipe set dialog");Place(content,Pad,Pad+Head,inner,body+Foot);
            var row=new Row{Root=content};rows.Add(row);
            string cancel=T("Cancel","Отмена","Abbrechen");
            if(setDialog==SetDialog.Create||setDialog==SetDialog.Rename)
            {
                SetCaption(content,setDialog==SetDialog.Create?T("Set name","Название набора","Name des Satzes"):T("Rename set","Название набора","Satz umbenennen"),0,0,inner,19);
                setNameField=ModCore.UI.TextInput(content,setDraft,null,T("Enter a name","Введите название","Name eingeben"),Mathf.RoundToInt(inner),26);
                Place((RectTransform)setNameField.transform,0,20,inner,26);
                setNameField.contentType=TMP_InputField.ContentType.Standard;
                setNameField.lineType=TMP_InputField.LineType.SingleLine;
                setNameField.characterLimit=CraftPinSets.MaxNameLength;
                setNameField.restoreOriginalTextOnEscape=false;
                setNameField.textComponent.fontSize=14;
                row.Field=setNameField;guard.Bind(setNameField);
                setNameField.onValueChanged.AddListener(value=>{setDraft=value;SetError("");});
                setErrorLabel=SetCaption(content,setError,0,46,inner,20);
                setErrorLabel.color=new Color32(238,155,105,255);
                float half=(inner-3)/2;
                setActions.Add(SetTextButton(content,T("Save","Сохранить","Speichern"),0,body,half,ConfirmName));
                SetTextButton(content,cancel,half+3,body,half,CancelSetDialog);
            }
            else
            {
                string prefix=setDialog==SetDialog.Delete?T("Delete: ","Удалить: ","Löschen: "):T("Activate: ","Активировать: ","Aktivieren: ");
                SetCaption(content,prefix+entry.Name,0,0,inner,20);
                Hover(content,0,0,inner,20,SetHelp(entry));
                string message=setDialog==SetDialog.Delete?T("Active recipes stay unchanged.","Активные рецепты не изменятся.","Aktive Rezepte bleiben unverändert."):
                    T("Add quantities or replace the active list?","Сложить количества или заменить список?","Mengen addieren oder aktive Liste ersetzen?");
                var note=SetCaption(content,message,0,21,inner,25);
                note.enableWordWrapping=true;note.color=ModCore.UI.C(Tone.Muted);
                setErrorLabel=SetCaption(content,setError,0,46,inner,20);
                setErrorLabel.color=new Color32(238,155,105,255);
                if(setDialog==SetDialog.Delete)
                {
                    float half=(inner-3)/2;
                    setActions.Add(SetTextButton(content,T("Delete","Удалить","Löschen"),0,body,half,ConfirmDelete));
                    SetTextButton(content,cancel,half+3,body,half,CancelSetDialog);
                }
                else
                {
                    float third=(inner-6)/3;
                    setActions.Add(SetTextButton(content,T("Add","Дополнить","Ergänzen"),0,body,third,()=>ConfirmActivate(true)));
                    setActions.Add(SetTextButton(content,T("Replace","Заменить","Ersetzen"),third+3,body,third,()=>ConfirmActivate(false)));
                    SetTextButton(content,cancel,2*(third+3),body,third,CancelSetDialog);
                }
            }
            UpdateSetControls(canEdit());
        }
        private void SetError(string message)
        {
            setError=message??"";if(setErrorLabel!=null)setErrorLabel.text=setError;
        }
        private void ConfirmName()
        {
            if(!Opened||!canEdit()||(setDialog!=SetDialog.Create&&setDialog!=SetDialog.Rename))return;
            CaptureSetDraft();
            switch(preferences.Sets.CheckName(setDraft,setDialog==SetDialog.Rename?setId:null))
            {
                case CraftPinSets.NameResult.Empty:SetError(T("Enter a name","Введите название","Name eingeben"));return;
                case CraftPinSets.NameResult.Duplicate:SetError(T("A set with this name exists","Набор с таким названием уже есть","Name bereits vorhanden"));return;
                case CraftPinSets.NameResult.Invalid:SetError(T("Invalid name (max. 64 characters)","Недопустимое название (до 64 символов)","Ungültiger Name (max. 64 Zeichen)"));return;
            }
            bool creating=setDialog==SetDialog.Create;
            bool saved=creating?preferences.SaveSet(setDraft,setSnapshot):preferences.RenameSet(setId,setDraft);
            if(!saved){SetError(T("Could not save set","Не удалось сохранить набор","Satz konnte nicht gespeichert werden"));return;}
            ResetSetDialog();
            if(creating)page=Math.Max(0,(preferences.Sets.Items.Count-1)/Math.Max(1,capacity));
            Rebuild();
        }
        private void ConfirmDelete()
        {
            if(!Opened||!canEdit()||setDialog!=SetDialog.Delete)return;
            if(!preferences.RemoveSet(setId)){SetError(T("Could not delete set","Не удалось удалить набор","Satz konnte nicht gelöscht werden"));return;}
            ResetSetDialog();Rebuild();
        }
        private void ConfirmActivate(bool append)
        {
            if(!Opened||!canEdit()||setDialog!=SetDialog.Activate)return;
            var entry=preferences.Sets.Find(setId);
            var preview=new CraftPins();
            if(entry==null||!preview.Restore(preferences.Pins.Serialize())||!preview.ApplySnapshot(entry.Snapshot,append))
            {SetError(T("Combined quantity is too large","Суммарное количество слишком велико","Gesamtmenge zu groß"));return;}
            if(!preferences.ActivateSet(setId,append)){SetError(T("Could not activate set","Не удалось активировать набор","Satz konnte nicht aktiviert werden"));return;}
            FinishActivation();
        }
        private void FinishActivation()
        {
            ResetSetDialog();view=View.Recipes;page=0;Rebuild();
        }
        private void UpdateSetControls(bool enabled)
        {
            foreach(var button in setActions)if(button!=null)button.interactable=enabled;
            if(saveCurrentButton!=null)saveCurrentButton.interactable=enabled&&preferences.Pins.Items.Count>0;
            if(setNameField!=null)setNameField.interactable=enabled;
        }
    }
}
