using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        bool KeepSettings=>!Application.isEditor && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ALPENGLOW_PLAYTEST"));
        bool fullScreen=true, narration=true, narrationAvailable, titleSettings;
        int windowWidth,windowHeight;

        void ApplyDisplay()
        {
            if(Application.isEditor) return;
            int width=Display.main.systemWidth, height=Display.main.systemHeight;
            if(fullScreen)
            {
                if(!Screen.fullScreen) Screen.SetResolution(width,height,FullScreenMode.FullScreenWindow);
            }
            else if(Screen.fullScreen)
            {
                int w=RoundToInt(width*.8f), h=RoundToInt(height*.8f);
                Screen.SetResolution(windowWidth>0 && windowWidth<width?windowWidth:w,
                    windowHeight>0 && windowHeight<height?windowHeight:h,FullScreenMode.Windowed);
            }
        }
        void ToggleDisplay()
        {
            if(!fullScreen && !Screen.fullScreen)
            {
                windowWidth=Screen.width;
                windowHeight=Screen.height;
            }
            fullScreen=!fullScreen;
            ApplyDisplay();
            if(KeepSettings) PlayerPrefs.SetInt("LaunchFullscreen",fullScreen?1:0);
            needsHud=true;
        }
        void DisplaySwitch() => Switch("Fullscreen","fit",fullScreen,ToggleDisplay,"fullscreen");
        void NarrationSwitch()
        {
            if(!narrationAvailable) return;
            Switch("Career narration","radio",narration,()=>{
                narration=!narration;
                if(!narration) narrator.Stop();
                StoreSettings();
                needsHud=true;
            },"narration");
        }
        void ReadSettings()
        {
            if(KeepSettings)
            {
                narration=PlayerPrefs.GetInt("CareerNarration",1)!=0;
                fullScreen=PlayerPrefs.GetInt("LaunchFullscreen",1)!=0;
                volume=Clamp01(PlayerPrefs.GetFloat("Volume",volume));
                muted=PlayerPrefs.GetInt("Mute",0)!=0;
                music=Clamp01(PlayerPrefs.GetFloat("Band",music));
                autoNight=PlayerPrefs.GetInt("AutoNight",1)>0;
                showLabels=PlayerPrefs.GetInt("ShowLabels",1)>0;
                fly=PlayerPrefs.GetInt("SpaceMouse",0)!=0;
                cap.inverted=PlayerPrefs.GetInt("CapInvert",0)&63;
                cap.speed=Clamp(PlayerPrefs.GetInt("CapSpeed",1),0,2);
                cap.swap=PlayerPrefs.GetInt("CapSwap",0)!=0;
                compactView=PlayerPrefs.GetInt("CompactView",0)>0;
                mapCollapsed=PlayerPrefs.GetInt("CompactMap",0)>0;
            }
            // Respect explicit capture and benchmark launch flags.
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-screen-fullscreen")>=0 || !KeepSettings)
                fullScreen=Application.isEditor || Screen.fullScreen;
            else ApplyDisplay();
        }
        void StoreSettings()
        {
            if(!KeepSettings) return;
            PlayerPrefs.SetInt("CareerNarration",narration?1:0);
            PlayerPrefs.SetInt("Mute",muted?1:0);
            PlayerPrefs.SetFloat("Volume",volume);
            PlayerPrefs.SetFloat("Band",music);
            PlayerPrefs.SetInt("AutoNight",autoNight?1:0);
            PlayerPrefs.SetInt("ShowLabels",showLabels?1:0);
            PlayerPrefs.SetInt("SpaceMouse",fly?1:0);
            PlayerPrefs.SetInt("CapInvert",cap.inverted);
            PlayerPrefs.SetInt("CapSpeed",cap.speed);
            PlayerPrefs.SetInt("CapSwap",cap.swap?1:0);
            PlayerPrefs.SetInt("CompactView",compactView?1:0);
            PlayerPrefs.SetInt("CompactMap",mapCollapsed?1:0);
        }
    }
}
