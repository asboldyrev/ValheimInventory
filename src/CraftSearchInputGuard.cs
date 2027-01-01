using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine.Events;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ValheimInventory
{
    // TextMeshPro receives raw Unity text/key events, independently of
    // Valheim's ZInput. Suppress the latter while our registered field is
    // editing. Use the existing chat-focus gate for game and mod consumers
    // (including Core's dispatcher); don't open a chat or native text dialog.
    // No global keyboard device disable, rebinding or caller-specific Q hack.
    internal sealed class CraftSearchInputGuard : IDisposable
    {
        private const BindingFlags Static=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
        private static CraftSearchInputGuard current;
        private readonly TextEntryFocus focus=new TextEntryFocus();
        private readonly Action<string> log;
        private Harmony harmony;
        private TMP_InputField ownerField;
        private bool selected;
        private readonly Dictionary<TMP_InputField,UnityAction<string>[]> listeners=new Dictionary<TMP_InputField,UnityAction<string>[] >();
        internal bool Available {get;private set;}
        internal CraftSearchInputGuard(Action<string> log){this.log=log;}
        internal bool Blocks
        {
            get
            {
                if(ownerField==null)return false;
                bool eligible=ownerField.isActiveAndEnabled && Player.m_localPlayer!=null && InventoryGui.IsVisible();
                if(!eligible)selected=false;
                bool pending=selected && EventSystem.current!=null &&
                    EventSystem.current.currentSelectedGameObject==ownerField.gameObject;
                return focus.Blocks(eligible,ownerField.isFocused || pending,Time.frameCount);
            }
        }
        private static bool Recognized(MethodInfo method,Type first)
        {
            if(method.ReturnType!=typeof(bool) || !method.IsStatic)return false;
            var parameters=method.GetParameters();
            return parameters.Length>0 && parameters[0].ParameterType==first &&
                parameters.Skip(1).All(p=>p.ParameterType==typeof(bool));
        }
        private void Patch(MethodBase method,string prefix=null,string postfix=null)
        {
            HarmonyMethod P(string name)=>name==null?null:new HarmonyMethod(
                typeof(CraftSearchInputGuard).GetMethod(name,Static));
            harmony.Patch(method,prefix:P(prefix),postfix:P(postfix));
        }
        internal void Install()
        {
            if(Available)return;
            try
            {
                // AccessTools also resolves an inherited Terminal.HasFocus,
                // in which case the postfix explicitly checks Chat identity.
                var chat=AccessTools.Method(typeof(Chat),"HasFocus",Type.EmptyTypes);
                var player=AccessTools.Method(typeof(Player),"TakeInput",Type.EmptyTypes);
                var controller=AccessTools.Method(typeof(PlayerController),"TakeInput",new[]{typeof(bool)});
                var actionNames=new[]{"GetButton","GetButtonDown","GetButtonUp"};
                var keyNames=new[]{"GetKey","GetKeyDown","GetKeyUp"};
                var methods=typeof(ZInput).GetMethods(Static);
                var actions=methods.Where(m=>actionNames.Contains(m.Name) && Recognized(m,typeof(string))).ToArray();
                var keys=methods.Where(m=>keyNames.Contains(m.Name) && Recognized(m,typeof(KeyCode))).ToArray();
                if(chat==null || chat.IsStatic || chat.ReturnType!=typeof(bool) ||
                    player==null || player.IsStatic || player.ReturnType!=typeof(bool) ||
                    controller==null || controller.IsStatic || controller.ReturnType!=typeof(bool) ||
                    !actions.Any(m=>m.Name=="GetButton") || !actions.Any(m=>m.Name=="GetButtonDown") ||
                    !keys.Any(m=>m.Name=="GetKeyDown"))
                {
                    log("Recipe search input guard unavailable: unsupported native input signatures. Search stays disabled.");
                    return;
                }
                harmony=new Harmony(InventoryPlugin.Guid+".craftsearchinput");
                current=this;
                Patch(chat,postfix:nameof(ChatFocus));
                Patch(player,postfix:nameof(GameplayInput));
                Patch(controller,postfix:nameof(GameplayInput));
                foreach(var m in actions)Patch(m,prefix:nameof(ActionInput));
                foreach(var m in keys)Patch(m,prefix:nameof(KeyboardInput));
                Available=true;
                log("Recipe search input guard installed: native focus, player input and "+(actions.Length+keys.Length)+" ZInput queries.");
            }
            catch(Exception e)
            {
                log("Recipe search input guard failed; search stays disabled: "+e.Message);
                Dispose();
            }
        }
        internal void Bind(TMP_InputField owner)
        {
            if(!Available || owner==null || listeners.ContainsKey(owner))return;
            UnityAction<string> enter=_=>{ownerField=owner;selected=true;focus.Enter(Time.frameCount);};
            UnityAction<string> leave=_=>Release(owner);
            listeners.Add(owner,new[]{enter,leave});
            owner.onSelect.AddListener(enter);
            owner.onDeselect.AddListener(leave);
            owner.onEndEdit.AddListener(leave);
        }
        internal void Release(TMP_InputField owner)
        {
            if(owner!=null && owner==ownerField){selected=false;focus.Leave(Time.frameCount);}
        }
        internal void Unbind(TMP_InputField owner)
        {
            if(ReferenceEquals(owner,null)||!listeners.TryGetValue(owner,out var actions))return;
            if(owner!=null)
            {
                owner.onSelect.RemoveListener(actions[0]);
                owner.onDeselect.RemoveListener(actions[1]);
                owner.onEndEdit.RemoveListener(actions[1]);
            }
            listeners.Remove(owner);
            if(ReferenceEquals(owner,ownerField)){ownerField=null;selected=false;focus.Reset();}
        }
        private static bool Blocking=>current!=null && current.Available && current.Blocks;
        private static void ChatFocus(object __instance,ref bool __result)
        {
            // Preserve genuine chat state; only advertise our keyboard
            // capture on the local game's chat, not another Terminal.
            if(!__result && __instance is Chat chat && chat==Chat.instance && Blocking)__result=true;
        }
        private static void GameplayInput(object __instance,ref bool __result)
        {
            if(__instance is Player player && player!=Player.m_localPlayer)return;
            if(__result && Blocking)__result=false;
        }
        private static bool ActionInput(ref bool __result)
        {
            if(!Blocking)return true;
            __result=false;return false;
        }
        private static bool KeyboardInput(KeyCode __0,ref bool __result)
        {
            // The UGUI pointer must still work: don't swallow raw mouse or
            // joystick KeyCode queries. Native game actions are blocked via
            // their named ZInput route and the native gameplay input gate.
            if(__0==KeyCode.None || (int)__0>=(int)KeyCode.Mouse0 || !Blocking)return true;
            __result=false;return false;
        }
        public void Dispose()
        {
            foreach(var field in listeners.Keys.ToArray())Unbind(field);
            Available=false;
            if(current==this)current=null;
            harmony?.UnpatchSelf();harmony=null;
        }
    }
}
