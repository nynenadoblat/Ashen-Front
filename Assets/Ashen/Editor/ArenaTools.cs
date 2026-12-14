using System;
using UnityEditor;
using UnityEngine;

namespace Ashen
{
    // Resolution presets and a reproducible sparring partner for Play Mode.
    public static class ArenaTools
    {
        [MenuItem("Ashen Front/Экран/Портрет 540 × 960")]
        public static void Portrait() => PlayModeWindow.SetCustomRenderingResolution(540,960,"Ashen Front Portrait");

        [MenuItem("Ashen Front/Экран/Альбом 960 × 540")]
        public static void Landscape() => PlayModeWindow.SetCustomRenderingResolution(960,540,"Ashen Front Landscape");

        [MenuItem("Ashen Front/Сражение/Автоигра за игрока")]
        static void Autoplay()
        {
            var game=UnityEngine.Object.FindAnyObjectByType<FrontGame>();
            if(!game || !EditorApplication.isPlaying || game.Phase!=1 || game.Escorting) return;
            game.Session.AutoPlayer=!game.Session.AutoPlayer;
            Debug.Log("Автоигра · "+(game.Session.AutoPlayer?"включена":"выключена"));
        }
        [MenuItem("Ashen Front/Сражение/Автоигра за игрока",true)]
        static bool CanAuto()
        {
            if(!EditorApplication.isPlaying)return false;
            var game=UnityEngine.Object.FindAnyObjectByType<FrontGame>();
            return game && game.Phase==1 && !game.Escorting;
        }
    }
}
