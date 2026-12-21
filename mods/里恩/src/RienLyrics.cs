using System;
using System.IO;
using BusCombat;
using Game;
using Newtonsoft.Json;
using UnityEngine;

namespace RienPartner
{
    internal static partial class Rien
    {
        static AudioSource RoofMusic(){
            if(!RoofMedia.CanPlay(BattleHelper.FightContent)||!PrefabSingleton<AudioManager>.HasInstance)return null;
            var manager=PrefabSingleton<AudioManager>.Instance;
            if(manager==null||manager.CurrentBgm?.Key!="rien_roof_saikai")return null;
            return manager.BgmSource;
        }
        static void StartRoofLyrics(BattleFightContent fight,BattleRole boss,BattleScore score){
            if(!RoofMedia.CanPlay(fight))return;
            if(roofLyrics!=null)roofLyrics.Dispose();
            try{
                var asm=typeof(Plugin).Assembly;
                using var reader=new StreamReader(asm.GetManifestResourceStream("Rien.Cinema.lyrics"));
                var json=reader.ReadToEnd();
                var track=JsonConvert.DeserializeObject<LyricTrack>(json.Substring(json.IndexOf('{')));
                // 近景挡住了前三句。完整开场从第四句开始，不补第三句的尾影。
                // 提前跳过则立刻回到整曲。越过第三句余影后也恢复整曲，下一圈从首句播放。
                track.FirstCue=3;
                var arrangement=new BattleArrangement(score,RoofMusic);
                bool second=false;
                AudioSource Source(){
                    if(!second&&Unmasked(boss))second=true;
                    var source=arrangement.Follow(second);
                    if(arrangement.Instrumental)track.FirstCue=0;
                    if(source!=null&&track.FirstCue==3&&playing==null){
                        float t=source.time+track.offset;
                        if(t<track.cues[3].start-track.lead||t>=track.cues[2].until)track.FirstCue=0;
                    }
                    return source;
                }
                using var png=asm.GetManifestResourceStream("Rien.Cinema.glyphs");
                using var bytes=new MemoryStream();png.CopyTo(bytes);
                // 原生屋顶正交半高 2.8。跟随屋顶坐标，特写由上层演出遮挡，退场后自然回到当前句。
                roofLyrics=SceneLyrics.Play(track,bytes.ToArray(),"rien_roof",5.6f,Source,
#if DEP_CURRENT
                    ()=>BattleHelper.FightContent==fight&&BattleHelper.Record?.ModuleInfo?.ModuleKey==RoofModule&&
#else
                    ()=>BattleHelper.FightContent==fight&&BattleHelper.Record?.ModuleKey==RoofModule&&
#endif
                        !BattleHelper.GameOptionIsBreak&&!fight.IsFightOver);
                roofLyrics.Accompaniment=arrangement;
                if(!string.IsNullOrEmpty(Sound.ResourceRoot))
                    roofLyrics.StartCoroutine(arrangement.Prepare(Path.Combine(Sound.ResourceRoot,"屋顶","SAIKAI_Inst.ogg")));
            }catch(Exception ex){Plugin.Warn("屋顶歌词不可用 "+ex);}
        }
    }
}
