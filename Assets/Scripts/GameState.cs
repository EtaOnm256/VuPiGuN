using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static TMPro.SpriteAssetUtilities.TexturePacker_JsonArray;
[CreateAssetMenu]
public class GameState : ScriptableObject
{
    public int progress = -1;
    public int progressStage = -1;

    public int skyindex = 0;

    public enum Destination
    {
        Mission,
        TestingRoom,
        Intermission,
        Garage,
        Reward,
        WorldMap,
        Title
    }

    public enum SubDestination_Intermission
    {
        FromWorldMap,
        FromTestRoom
    }

  

    [System.Serializable]
    public class Chapter
    {
        public string name;
        public int[] stages;
        public int bossStage;
        public bool hasShop;
    }

    public Chapter[] chapters;

    [System.Serializable]
    public class JourneyInChapter
    {
        public string name;
        public List<int> index_in_chapter;
    }

    public List<JourneyInChapter> journeyPlan = new List<JourneyInChapter>();

    public Destination destination = Destination.WorldMap;
    public Loading.Destination loadingDestination;
    public SubDestination_Intermission subDestination_Intermission = SubDestination_Intermission.FromWorldMap;

    public int gold = 2000;
    public int fame = 0;
    public List<IntermissionButton.ShopItemWeapon> inventryWeapons = new List<IntermissionButton.ShopItemWeapon>();
    public List<IntermissionButton.ShopItemParts> inventryParts = new List<IntermissionButton.ShopItemParts>();
    public string rightWeapon_name;
    public string shoulderWeapon_name;
    public IntermissionButton.ShopItemWeapon.Type subWeaponType;

    public RobotController.ItemFlag itemFlag;

    public GameObject player_variant;
    public List<IntermissionButton.ShopItemWeapon> shopWeapons = new List<IntermissionButton.ShopItemWeapon>();
    public List<IntermissionButton.ShopItemParts> shopParts = new List<IntermissionButton.ShopItemParts>();

    public Army army_enemy;
    public Army army_friend;

    public List<UniqueUnit> uniqueUnits;

    [ContextMenu("Reset Journey")]
    public void Reset_Journey()
    {
        progress =  0;
        progressStage = 1;
        destination = Destination.Intermission;
        subDestination_Intermission = GameState.SubDestination_Intermission.FromWorldMap;
        gold = 3000;
        fame = 0;
        inventryWeapons.Clear();
        inventryParts.Clear();
        rightWeapon_name = "";
        shoulderWeapon_name = "";
        itemFlag = 0;
        skyindex = -1;
        army_enemy = null;
        army_friend = null;

        foreach (UniqueUnit uniqueUnit in uniqueUnits)
        {
            uniqueUnit.alive = true;
        }
        MakeJourneyPlan();
    }

    private void MakeJourneyPlan()
    {
        journeyPlan.Clear();

        foreach(var chapter in chapters)
        {
            JourneyInChapter journeyInChapter = new JourneyInChapter { index_in_chapter = Enumerable.Range(0, chapter.stages.Length).OrderBy(x => System.Guid.NewGuid()).ToList()
            , name = chapter.name };

            journeyPlan.Add(journeyInChapter);
        }
    }
    [ContextMenu("Save")]
    private void Save()
    {
#if UNITY_EDITOR
        EditorUtility.SetDirty(this);
        AssetDatabase.SaveAssets();
#endif
    }

    public int GetMaxProgress()
    {
        int progressCount = 0;
        foreach(var chapter in chapters)
        {
            progressCount += chapter.stages.Length;
            progressCount += 1; //boss;

            if(chapter.hasShop)
            {
                progressCount += 1;
            }
        }
        return progressCount;
    }



    public (Destination, int) GetNextStage_UpdateSkyIndex()
    {
        int progress_seek = 1;

        foreach (var chapter in chapters)
        {
            skyindex = 0;

            if (chapter.stages.Length > 0)
            {
                foreach (var idx in journeyPlan.Find(x => x.name == chapter.name).index_in_chapter)
                {
                    if (progress_seek == progress)
                        return (Destination.Garage,chapter.stages[idx]);

                    skyindex++;

                    progress_seek++;
                }
            }

            /**/

            skyindex = 0;

            if (progress_seek == progress)
                return (Destination.Garage, chapter.bossStage);

            progress_seek++;

            if (progress_seek == progress)
                return (Destination.Intermission, 0);

            progress_seek++;
        }

        return (Destination.Title,0);
    }
}
