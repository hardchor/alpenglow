using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // All clips are local. Mixer levels follow camera distance and guest motion,
    // with an independent audio clock so changing simulation speed never changes pitch.
    public sealed partial class OpeningDay
    {
        AudioSource air,burner,song,feedback,narrator;
        ResortRecordings recordings;
        AudioClip personal;
        float volume=.68f,music=.72f,nextMix;
        int previousGate,oldGoals,track;
        Season heard;
        Slalom timed;
        Incident warning;
        bool loadingSong,muted,started,suspended;
        public float SongTime => song && song.clip?song.time:0;
        string TrackTitle=>personal?personal.name:recordings.songs[track].title;
        void SetupSound()
        {
            AudioSource Source(string name=null)
            {
                var channel=gameObject.AddComponent<AudioSource>();
                channel.playOnAwake=false;
                channel.loop=name!=null;
                channel.spatialBlend=0;
                channel.dopplerLevel=0;
                channel.volume=0;
                if(name!=null) channel.clip=Resources.Load<AudioClip>("Sound/"+name);
                return channel;
            }
            recordings=new ResortRecordings(transform);
            air=Source("Wind"); burner=Source("Burner");
            song=Source(); feedback=Source();
            narrator=Source();
            narrationAvailable=Resources.Load<AudioClip>("Recordings/Narrator/Inheritance")!=null;
        }

        [Flags] enum VoiceLine { Inheritance=1, Guest=2, Dusk=4 }
        float nextLine;
        float ambience=1;
        void Narrate(VoiceLine line)
        {
            if(!narrationAvailable || !Game.InCareer || Visiting || Title || Race!=null || muted || !narration || volume<=0) return;
            var career=Game.s.career;
            if((career.narrationHeard & (int)line)!=0 || Time.unscaledTime<nextLine) return;
            var clip=Resources.Load<AudioClip>("Recordings/Narrator/"+line);
            // The public source build omits the studio recordings.
            if(!clip) return;
            career.narrationHeard|=(int)line;
            nextLine=Time.unscaledTime+clip.length+10;
            narrator.clip=clip;
            narrator.volume=volume;
            narrator.Play();
            dirty=true;
        }
        void MixNarration(float level)
        {
            if(narrator.isPlaying && (Title || Visiting || Race!=null || level<=0 || !narration))
                narrator.Stop();
            if(level>0 && Following?.mode==Activity.Ski && !Paused && Game.InCareer && !Manual)
                Narrate(VoiceLine.Guest);
            narrator.volume=level;
            ambience=MoveTowards(ambience,narrator.isPlaying ? .38f : 1f,narrator.isPlaying ? .16f : .05f);
        }
        partial void ShutdownSound()
        {
            if(personal) Destroy(personal);
        }
        void ToggleSound()
        {
            muted=!muted;
            StoreSettings();
            nextMix=0;
            if(Title) { needsHud=true; return; }
            if(Page=="Menu") needsHud=true;
            Notify(muted?"Muted":"Sound on");
        }
        void Chime(string id,float level=.82f)
        {
            if(!feedback || feedback.volume<=0) return;
            var clip=Resources.Load<AudioClip>("Sound/"+id);
            if(clip) feedback.PlayOneShot(clip,level);
        }
        void ResetSong()
        {
            song.Stop();
            song.volume=0;
            song.clip=null;
            suspended=started=false;
        }
        void MixMusic(float master,Vector3 eye)
        {
            float stage=Title?.64f:Race!=null || Game.s.tick>=Season.LastDance?0:
                watch==Watch.Band || Assignment=="apres"?1:
                Clamp01(1-Vector3.Distance(eye,map.Ground(Game.StageCentre,2))/88)*
                Clamp01(1-(IsTracking?followRange:range)/155);
            float gain=stage*music*master;
            if(gain<=0)
            {
                if(started && !suspended && song.isPlaying) { song.Pause(); suspended=true; }
                song.volume=0;
                return;
            }
            if(suspended) { song.UnPause(); suspended=false; }
            else if(started && !song.isPlaying && !personal && !Title)
            {
                recordings.Shot("applause",.2f*stage*music);
                track=(track+1)%recordings.songs.Count;
                ResetSong();
            }
            if(!started)
            {
                song.clip=Title?recordings.Next("first-chair"):personal?personal:recordings.songs[track].Next();
                song.loop=Title || personal!=null;
                song.Play();
                started=true;
            }
            song.volume=Lerp(song.volume,gain*(personal?.23f:.71f),.39f);
        }
#if UNITY_EDITOR
        public bool PreviewAudio {get;set;}
#endif
        partial void AudioUpdate()
        {
            if(!song) return;
            if(Time.unscaledTime>=nextMix) MixAudio();
            var clip=song.clip;
            bool enabled=clip && !muted && volume>0 && music>0 && (Title || ambience>0) && !loadingSong;
            int chart=personal && !Title || !clip?-1:clip.name switch {
                "last-run-home"=>0, "first-chair"=>1, "northern-lights"=>2, "valley-two-step"=>3, "last-bus"=>4, _=>-1
            };
            world.Music(enabled && song.isPlaying && song.volume>0,Paused && !Title,
                clip?song.timeSamples/(double)clip.frequency:0,chart<0 || Title?120:recordings.songs[track].bpm,chart);
        }
        void MixAudio()
        {
            nextMix=Time.unscaledTime+.041f;
            var g=Game; var s=g.s;
            bool focused=Application.isFocused;
#if UNITY_EDITOR
            focused|=PreviewAudio;
#endif
            float baseVolume=muted || !focused?0:volume;
            MixNarration(baseVolume);
            float master=Paused?0:baseVolume*ambience;
            feedback.volume=baseVolume;
            // Restart the mix on entry or departure, never when the
            // live Saalbach background loops under the same menu.
            var resort=Title?null:g;
            if(heard!=resort)
            {
                heard=resort; oldGoals=s.goals;
                warning=s.incident; timed=null;
                ResetResortMix();
                ResetSong();
                track=0;
            }
            if(Title)
            {
                MixMusic(baseVolume,view.transform.position);
                if(burner.isPlaying) burner.Stop();
                if(feedback.isPlaying) feedback.Stop();
                if(baseVolume<=0) air.Stop();
                else
                {
                    air.volume=baseVolume*.052f;
                    air.pitch=1;
                    if(!air.isPlaying) air.Play();
                }
                return;
            }
            if(timed!=Race) { timed=Race; previousGate=0; }
            if(s.incident!=warning)
            {
                if(s.incident!=null) Chime("Alert");
                warning=s.incident;
            }
            if(s.goals!=oldGoals) { oldGoals=s.goals; Chime("Bonus"); }
            if(Race!=null && previousGate<Race.next)
            {
                previousGate=Race.next;
                Chime(Race.flash?.StartsWith("Gate")==true?"Gate":"Miss");
            }
            if(recordings.Enter("finish",Race is {Complete:true,timeout:false}?Race:null) && baseVolume>0)
                feedback.PlayOneShot(recordings.Next("cheer"),.32f);
            var eye=view.transform.position;
            recordings.Begin(master);
            MixMusic(master,eye);
            if(master<=0)
            {
                if(air.isPlaying) air.Stop();
                if(burner.isPlaying) burner.Stop();
                if(baseVolume<=0 && feedback.isPlaying) feedback.Stop();
                recordings.Silence(false);
                return;
            }
            var p=replay>=0 && Race is {free:true}?Race.ghost:Race?.rider??Following??(watch==Watch.Photo && subjectId>0?g.Person(subjectId):null);
            bool skiing=p?.mode==Activity.Ski && (Race==null || Race.count==0 && !Race.finished);
            bool lift=watch==Watch.Lift || p?.mode==Activity.Lift;
            bool crossing=p?.mode==Activity.Crossing && p.trip?.ski==true;
            float velocity=skiing || crossing?Clamp01(p.speed/13):0;
            if(Race?.partner is {finished:false,count:0} second) velocity=Max(velocity,Clamp01(second.rider.speed/13));
            float wave=.5f*Sin(Time.unscaledTime*.75f)+.27f*Sin(Time.unscaledTime*1.35f)+.17f*Sin(Time.unscaledTime*2.15f);
            float altitude=Clamp01((eye.y-16)/180);
            float flame=0;
            if(watch==Watch.Balloon || Assignment=="balloon") world.Balloon(g,watch==Watch.Balloon?watchId:0,out flame);
            void Mix(AudioSource channel,float gain,float pitch)
            {
                channel.volume=Lerp(channel.volume,master*gain,.39f);
                channel.pitch=Clamp(pitch,.45f,2);
                if(channel.volume<.00015f)
                {
                    if(channel.isPlaying) channel.Stop();
                }
                else if(!channel.isPlaying) channel.Play();
            }
            float rush=world.Helmet && p!=null && !Paused?.29f*SmoothStep(0,1,p.speed/21):0;
            Mix(air,(rush+.05f+.075f*altitude+.04f*velocity+(lift?.028f:0)+(g.Weather.cm>0?.05f:0))*(1+.2f*wave),
                .87f+.58f*velocity+.26f*wave+.39f*altitude);
            Mix(burner,flame*.27f,.82f+wave*.17f);
            MixResort(eye,p,skiing || crossing);
            recordings.End();
        }

        void HouseTrack(int index)
        {
            if(Game.s.tick>=Season.LastDance) { Notify("The band returns at 08:00"); return; }
            if(muted) ToggleSound();
            ChooseTrack(null);
            track=index;
            if(Paused) Speed(1);
            Track(Watch.Band);
        }

        string MusicDir => Path.Combine(Path.GetDirectoryName(regular.path),"Music");
        partial void SoundMenu()
        {
            Switch("Sound","sound",!muted,ToggleSound,"toggle-sound");
            NarrationSwitch();
            void Volume(string title,float start,Action<float> apply)
            {
                var value=start;
                Stat(title,()=>RoundToInt(100*value)+"%");
                PercentSlider("volume-"+title,title+" volume",RoundToInt(start*100),percent=>{
                    value=percent*.01f; apply(value); nextMix=0;
                });
            }
            Volume("Master",volume,n=>volume=n);
            Volume("Band",music,n=>music=n);
            MenuItem("Stage music","sound",()=>ShowPause(PauseView.Music),"to-Music");
        }
        void MusicMenu()
        {
            Section("On stage");
            Live(body,()=>TrackTitle,"story bold");
            Act("Watch the band",()=>Track(Watch.Band),"primary");
            Section("House set");
            for(int i=0;i<recordings.songs.Count;i++)
            {
                int index=i;
                var cue=recordings.songs[i];
                Act(cue.title,()=>HouseTrack(index),name:"song-"+cue.id);
            }
            Section("Local music");
            Note("Add MP3, WAV or Ogg files to Music, then refresh. Playback lasts for this visit.");
            Pair("Open folder",()=>{
                try {
                    Directory.CreateDirectory(MusicDir);
                    Application.OpenURL(new Uri(MusicDir+Path.DirectorySeparatorChar).AbsoluteUri);
                }
                catch(Exception) { Notify("Cannot open the Music folder"); }
            },"Refresh",()=>needsHud=true);
            if(loadingSong) { Note("Loading track…"); return; }
            if(Directory.Exists(MusicDir))
            {
                try
                {
                    foreach(string path in Directory.GetFiles(MusicDir))
                    {
                        var type=Path.GetExtension(path).ToLowerInvariant() switch {
                            ".wav"=>AudioType.WAV,".mp3"=>AudioType.MPEG,".ogg"=>AudioType.OGGVORBIS,_=>AudioType.UNKNOWN
                        };
                        if(type==AudioType.UNKNOWN) continue;
                        Act(Path.GetFileName(path),()=>StartCoroutine(LoadMusic(path,type)));
                    }
                }
                catch(IOException) { Note("Music folder unavailable."); }
                catch(UnauthorizedAccessException) { Note("No read access to Music."); }
            }
            if(Page!="Menu") Act("Sound settings",()=>OpenSettings(1));
        }
        // An .ogg container may hold FLAC or Opus. Check its first packet
        // before asking Unity's Vorbis decoder to open it.
        static bool Vorbis(string path)
        {
            try
            {
                using var input=File.OpenRead(path);
                using var bytes=new BinaryReader(input);
                if(input.Length<27 || System.Text.Encoding.ASCII.GetString(bytes.ReadBytes(4))!="OggS") return false;
                input.Position=26;
                int segments=input.ReadByte();
                if(segments<1) return false;
                input.Position=27+segments;
                return input.ReadByte()==1 && System.Text.Encoding.ASCII.GetString(bytes.ReadBytes(6))=="vorbis";
            }
            catch(IOException) { return false; }
            catch(UnauthorizedAccessException) { return false; }
        }
        IEnumerator LoadMusic(string path,AudioType type)
        {
            if(loadingSong) yield break;
            if(type==AudioType.OGGVORBIS && !Vorbis(path))
            {
                Notify("Choose an Ogg Vorbis, MP3 or WAV file");
                yield break;
            }
            var visit=Game;
            loadingSong=needsHud=true;
            using var request=UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri,type);
            yield return request.SendWebRequest();
            loadingSong=false;
            needsHud=true;
            if(Title || Game!=visit) yield break;
            if(request.result!=UnityWebRequest.Result.Success) { Notify("Cannot play this recording"); yield break; }
            var clip=DownloadHandlerAudioClip.GetContent(request);
            if(!clip) { Notify("Recording unavailable"); yield break; }
            clip.name=Path.GetFileNameWithoutExtension(path);
            ChooseTrack(clip);
            Notify("Selected "+clip.name);
        }
        void ChooseTrack(AudioClip clip)
        {
            ResetSong();
            if(personal) Destroy(personal);
            personal=clip; track=0;
            needsHud=true;
        }
    }
}
