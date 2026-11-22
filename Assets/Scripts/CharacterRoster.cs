using UnityEngine;

namespace Stormfall
{
    public static class CharacterRoster
    {
        public static readonly string[] Names={"胡桃","芭芭拉","雷电将军","神里绫华","宵宫","甘雨","八重神子","刻晴","绮良良","莱依拉","芙宁娜","娜维娅","妮露","申鹤","珊瑚宫心海","萝薇"};
        public static readonly string[] Sources={"HuTao_Github","Barbara_OfficialMMD","Raiden_OfficialMMD","Ayaka_OfficialMMD","Yoimiya_OfficialMMD","Ganyu_OfficialMMD","YaeMiko_OfficialMMD","Keqing_OfficialMMD","Kirara_OfficialMMD","Layla_OfficialMMD","Furina_OfficialMMD","Navia_OfficialMMD","Nilou_OfficialMMD","Shenhe_OfficialMMD","Kokomi_OfficialMMD","LuoWei_UserProvided"};
        public static readonly string[] Paths=CreatePaths();
        static string[] CreatePaths(){var paths=new string[Names.Length];for(int i=0;i<paths.Length;i++)paths[i]="Stormfall/Characters/AnimeFemale_"+(char)('A'+i);return paths;}
        public static int BotIndex(int index,int seed)=>(int)(((uint)seed+(uint)Mathf.Max(0,index))%(uint)Names.Length);
    }
    public partial class StormGame
    {
        public int PlayerCharacterIndex=>automated?0:Mathf.Clamp(PlayerPrefs.GetInt("storm.character",0),0,CharacterRoster.Names.Length-1);
        public void NextPlayerCharacter()
        {
            SelectPlayerCharacter((PlayerCharacterIndex+1)%CharacterRoster.Names.Length);
        }
        public bool SelectPlayerCharacter(int index)
        {
            if(state!=MatchState.Menu||index<0||index>=CharacterRoster.Names.Length)return false;
            PlayerPrefs.SetInt("storm.character",index);PlayerPrefs.Save();return true;
        }
    }
}
