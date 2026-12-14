using System;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using System.IO;

namespace Ashen
{
    public static class FrontSetup
    {
        const string ScenePath="Assets/Scenes/Ashen Front.unity";
        const string SourceFont="Assets/TextMesh Pro/Fonts/LiberationSans.ttf";
        const string PlayFont="Assets/Ashen/Resources/Ashen/UI/FrontSans.ttf";
        const string Rules="Assets/Ashen/Balance.asset";
        const string Request="Library/AshenSetup.request";
        [InitializeOnLoadMethod]
        static void Restore()
        {
            if(File.Exists(Request))EditorApplication.delayCall+=Ready;
        }
        static void Ready()
        {
            if(!File.Exists(Request))return;
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling||EditorApplication.isUpdating)
            {
                EditorApplication.delayCall+=Ready;
                return;
            }
            if(EditorSceneManager.GetActiveScene().isDirty)
            {
                Debug.LogWarning("Ashen Front · сохраните текущую сцену перед настройкой");
                return;
            }
            if(!File.Exists(SourceFont))
            {
                if(SessionState.GetBool("Ashen.Import",false))
                {
                    if(EditorApplication.timeSinceStartup-SessionState.GetFloat("Ashen.ImportTime",0)<120)
                        EditorApplication.delayCall+=Ready;
                    else Debug.LogError("Не завершён импорт TMP");
                    return;
                }
                SessionState.SetBool("Ashen.Import",true);
                SessionState.SetFloat("Ashen.ImportTime",(float)EditorApplication.timeSinceStartup);
                TMPro.TMP_PackageResourceImporter.ImportResources(true,false,false);
                EditorApplication.delayCall+=Ready;
                return;
            }
            Setup();
        }
        [MenuItem("Ashen Front/Подготовить игровую сцену")]
        public static void Setup()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorSceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Сначала сохраните сцену и выйдите из Play Mode.");
            if(!File.Exists(SourceFont))
            {
                File.WriteAllText(Request,"prepare");
                SessionState.SetBool("Ashen.Import",false);Restore();return;
            }
            if(!File.Exists(PlayFont) && !AssetDatabase.CopyAsset(SourceFont,PlayFont))
                throw new IOException("Не удалось подготовить шрифт для Canvas");
            const string materialPath="Assets/Ashen/Resources/ForgeActors.mat";
            if(!File.Exists(materialPath))
            {
                var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Ashen/Resources/Forge.shader");
                if(!shader)throw new InvalidDataException("Не найден шейдер Forge");
                AssetDatabase.CreateAsset(new Material(shader){enableInstancing=true},materialPath);
            }
            var balance=AssetDatabase.LoadAssetAtPath<BattleRules>(Rules);
            if(!balance)
            {
                balance=ScriptableObject.CreateInstance<BattleRules>();
                AssetDatabase.CreateAsset(balance,Rules);
            }
            if(!File.Exists(ScenePath))
            {
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var cam=new GameObject("Tactical camera",typeof(Camera),typeof(AudioListener));
                cam.tag="MainCamera";
                cam.transform.rotation=Quaternion.Euler(balance.tilt,-balance.turn,0);
                cam.transform.position=-cam.transform.forward*29;
                var sun=new GameObject("Sun · Ferrous Valley").AddComponent<Light>();
                sun.type=LightType.Directional;sun.color=new Color(1,.91f,.8f);sun.intensity=1.48f;
                sun.shadows=LightShadows.Soft;sun.shadowStrength=.66f;sun.transform.rotation=Quaternion.Euler(47,142,0);
                RenderSettings.sun=sun;
                RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;
                RenderSettings.fogColor=new Color(.49f,.38f,.32f);RenderSettings.fogStartDistance=95;RenderSettings.fogEndDistance=295;
                new GameObject("UI Input",typeof(EventSystem),typeof(InputSystemUIInputModule));
                var sceneRoot=new GameObject("Ashen Front").AddComponent<FrontGame>();
                sceneRoot.Rules=balance;
                if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException(ScenePath);
            }
            else EditorSceneManager.OpenScene(ScenePath);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            PlayerSettings.productName="Ashen Front";
            PlayerSettings.defaultInterfaceOrientation=UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait=true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown=true;
            PlayerSettings.allowedAutorotateToLandscapeLeft=true;
            PlayerSettings.allowedAutorotateToLandscapeRight=true;
            PlayerSettings.defaultScreenWidth=540;PlayerSettings.defaultScreenHeight=960;
            AssetDatabase.SaveAssets();
            if(File.Exists(Request))File.Delete(Request);
            Debug.Log("ASHEN_READY · "+ScenePath);
        }
    }
}
