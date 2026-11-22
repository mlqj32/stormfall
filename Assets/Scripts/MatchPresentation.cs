using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Stormfall
{
    public static class PlayerProfile
    {
        public const string Key="storm.player.name";
        public static string Name=>Clean(PlayerPrefs.GetString(Key,"先锋"));
        public static string Clean(string value)
        {
            var result=new StringBuilder();int count=0;
            var letters=StringInfo.GetTextElementEnumerator(value??"");
            while(letters.MoveNext()&&count<16)
            {
                string letter=letters.GetTextElement();
                if(char.IsControl(letter[0])||letter=="<"||letter==">"||letter[0]=='\u202e'||letter[0]=='\u202d')continue;
                result.Append(letter);count++;
            }
            string name=result.ToString().Trim();return name.Length==0?"先锋":name;
        }
        public static void Save(string value){PlayerPrefs.SetString(Key,Clean(value));PlayerPrefs.Save();}
        static readonly string[] Nicknames={"晚风也温柔","不许抢我空投","摸鱼小熊","落日飞车","今天也要吃鸡","一只小菜鸟","月亮邮递员","银河便利店","别打我队友","芝士雪豹","等风也等你","小熊不熬夜","人间观察员","橘子汽水","枪法随缘","巷口等风","雾里看海","一颗小土豆","空投签收员","脆皮大学生","山海皆可平","努力不白给","奶茶少冰","听风入眠","逮到一只云","快乐打工人","星河入梦","我先探个路","落地先喝水","可乐要加冰","路过的高手","今晚早点睡"};
        public static string BotName(int index,int seed)
        {
            int offset=(int)((uint)seed%(uint)Nicknames.Length);int i=Mathf.Max(0,index);
            return Nicknames[(i+offset)%Nicknames.Length]+(i>=Nicknames.Length?"·"+(i/Nicknames.Length+1):"");
        }
    }
    public static class CrosshairStyle
    {
        public enum Shape { Unarmed, Cross, Ring, Chevron, Brackets, Dot }
        public static Shape For(Weapon weapon)
        {
            if(weapon==null)return Shape.Unarmed;
            switch(weapon.category){case WeaponClass.Shotgun:return Shape.Ring;case WeaponClass.Sniper:case WeaponClass.DMR:return Shape.Chevron;case WeaponClass.LMG:return Shape.Brackets;case WeaponClass.Pistol:return Shape.Dot;default:return Shape.Cross;}
        }
        public static float Gap(Weapon weapon,float movement,bool aiming,float recoil)
        {return Mathf.Clamp((aiming?3:5)+(weapon==null?0:weapon.spread*1.8f)+Mathf.Clamp01(movement/8.6f)*(aiming?2:5)+Mathf.Clamp01(recoil)*30,3,24);}
    }
    public partial class StormGame
    {
        public float FinishedAt {get;private set;}=-100;
        public float ResultAge=>Mathf.Max(0,Time.unscaledTime-FinishedAt);
        public string LastElimination {get;private set;}="";
        public string PlayerKillText {get;private set;}="";
        public float PlayerKillUntil {get;private set;}
        public readonly List<float> killfeedTimes=new List<float>();
        public void ResetMatchPresentation(){FinishedAt=-100;LastElimination=PlayerKillText="";PlayerKillUntil=0;killfeedTimes.Clear();}
        public static string EliminationTool(Combatant source,string cause)
        {
            if(!string.IsNullOrEmpty(cause))return cause;
            if(source is PlayerAgent p)return p.HasWeapon?p.Current.name:"徒手";
            if(source is BotAgent b)return b.HasWeapon?Weapon.All[b.weaponType].name:"徒手";
            return "环境伤害";
        }
        public static string EliminationText(Combatant victim,Combatant source,bool headshot,string cause)
        {
            if(!source)return (string.IsNullOrEmpty(cause)?"环境伤害":cause)+" 淘汰 "+(victim?victim.callsign:"未知玩家");
            string who=source.callsign;
            return who+" 使用 "+EliminationTool(source,cause)+(headshot?" 爆头淘汰 ":" 淘汰 ")+(victim?victim.callsign:"未知玩家");
        }
        public void RecordElimination(Combatant victim,Combatant source,bool headshot,string cause)
        {
            string text=EliminationText(victim,source,headshot,cause);
            killfeed.Add(text);killfeedTimes.Add(Time.unscaledTime);feedTimer=0;
            while(killfeed.Count>4){killfeed.RemoveAt(0);if(killfeedTimes.Count>0)killfeedTimes.RemoveAt(0);}
            if(victim&&victim.isPlayer)LastElimination=text;
            if(source&&source.isPlayer&&source!=victim){PlayerKillText=text;PlayerKillUntil=Time.unscaledTime+2.8f;}
        }
        public void TickKillfeed()
        {
            // Each entry expires independently, including arena modes.
            while(killfeedTimes.Count>killfeed.Count)killfeedTimes.RemoveAt(0);
            while(killfeed.Count>0&&killfeedTimes.Count>0&&Time.unscaledTime-killfeedTimes[0]>6)
            {killfeed.RemoveAt(0);killfeedTimes.RemoveAt(0);}
            if(killfeed.Count>0&&killfeedTimes.Count==0){feedTimer+=Time.deltaTime;if(feedTimer>7){killfeed.RemoveAt(0);feedTimer=0;}}
        }
        void BeginResultPresentation()
        {
            FinishedAt=Time.unscaledTime;
            if(player)player.HideHeldWeapons();
            if(StormFX.I)StormFX.I.ResetMatchEffects();
            if(!GetComponent<ResultCamera>())gameObject.AddComponent<ResultCamera>();
        }
    }
    // Keep the real scene visible during the outcome reveal; use a collision-safe camera move.
    public sealed class ResultCamera : MonoBehaviour
    {
        void LateUpdate()
        {
            var g=StormGame.I;if(!g||g.state!=MatchState.Finished||!g.player||!g.cam)return;
            Vector3 anchor=g.player.transform.position+Vector3.up*(g.player.dead?.55f:1.1f);
            Vector3 offset=g.player.transform.rotation*new Vector3(3,1.9f,-4.5f);float length=offset.magnitude;
            foreach(var h in Physics.RaycastAll(anchor,offset/length,length,~0,QueryTriggerInteraction.Ignore))
                if(!h.collider.GetComponentInParent<Combatant>())length=Mathf.Min(length,Mathf.Max(.65f,h.distance-.25f));
            g.cam.transform.position=Vector3.Lerp(g.cam.transform.position,anchor+offset.normalized*length,1-Mathf.Exp(-2.8f*Time.unscaledDeltaTime));
            g.cam.transform.rotation=Quaternion.Slerp(g.cam.transform.rotation,Quaternion.LookRotation(anchor-g.cam.transform.position),1-Mathf.Exp(-3*Time.unscaledDeltaTime));
            g.cam.fieldOfView=Mathf.Lerp(g.cam.fieldOfView,62,1-Mathf.Exp(-3*Time.unscaledDeltaTime));
        }
    }
}
