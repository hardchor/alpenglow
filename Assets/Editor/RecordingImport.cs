using UnityEditor;
using UnityEngine;

namespace Alpenglow
{
    // Restrict initial settings to the shared exports. Their channel layout and
    // gain are baked at source. Keep custom music and existing clips untouched.
    sealed class RecordingImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if(!assetPath.StartsWith("Assets/Resources/Recordings/",System.StringComparison.Ordinal)) return;
            var importer=(AudioImporter)assetImporter;
            if(!importer.importSettingsMissing) return;
            importer.forceToMono=false;
            using var data=new SerializedObject(importer);
            data.FindProperty("m_Normalize").boolValue=false;
            data.ApplyModifiedPropertiesWithoutUndo();
            var settings=importer.defaultSampleSettings;
            settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
            // Mono effects and stereo songs have different memory costs.
            var catalogue=System.IO.File.ReadAllText("Assets/Resources/Recordings/Catalog.json");
            var list=JsonUtility.FromJson<ResortRecordings.Index>(catalogue);
            string id=System.IO.Path.GetFileNameWithoutExtension(assetPath);
            foreach(var cue in list.cues)
                if(System.Array.IndexOf(cue.takes,id)>=0)
                {
                    settings.loadType=cue.mode=="music"?AudioClipLoadType.Streaming:
                        cue.mode=="loop"?AudioClipLoadType.CompressedInMemory:AudioClipLoadType.DecompressOnLoad;
                    importer.defaultSampleSettings=settings;
                    return;
                }
        }
    }
}
