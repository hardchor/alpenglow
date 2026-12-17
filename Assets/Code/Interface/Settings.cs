using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        bool KeepSettings=>!Application.isEditor && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ALPENGLOW_PLAYTEST"));
        void ReadSettings()
        {
            if(KeepSettings)
            {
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
        }
        void StoreSettings()
        {
            if(!KeepSettings) return;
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
