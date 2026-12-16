using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ScrapFactoryTools
{
    [MenuItem("Scrap Factory/Открыть песочницу")]
    public static void Sandbox() => Open("FactorySandbox");
    [MenuItem("Scrap Factory/Открыть AR-размещение")]
    public static void AR() => Open("ARPlacement");
    private static void Open(string scene)
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Сначала останови Play Mode."); return; }
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene("Assets/Scenes/" + scene + ".unity");
    }
    [MenuItem("Scrap Factory/Настройки демозабега")]
    public static void Rules() => Select("Assets/Prototype/DemoRules.asset");
    [MenuItem("Scrap Factory/Общий префаб фабрики")]
    public static void Factory() => Select("Assets/Prototype/FactoryRoot.prefab");
    private static void Select(string path) { Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(path); EditorGUIUtility.PingObject(Selection.activeObject); }
    [MenuItem("Scrap Factory/Портретное окно 720 × 1280")]
    public static void Portrait()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Assembly assembly = typeof(Editor).Assembly;
        Type viewType = assembly.GetType("UnityEditor.GameView");
        EditorWindow view = EditorWindow.GetWindow(viewType);
        Type sizesType = assembly.GetType("UnityEditor.GameViewSizes");
        object sizes = typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance",BindingFlags.Public|BindingFlags.Static).GetValue(null);
        object group = sizesType.GetMethod("GetGroup",flags).Invoke(sizes,new[] { sizesType.GetProperty("currentGroupType",flags).GetValue(sizes) });
        int count = (int)group.GetType().GetMethod("GetTotalCount",flags).Invoke(group,null);
        int selected = -1;
        for (int i=0;i<count;i++)
        {
            object size = group.GetType().GetMethod("GetGameViewSize",flags).Invoke(group,new object[]{i});
            if ((string)size.GetType().GetProperty("baseText",flags).GetValue(size) == "Scrap Factory Portrait") selected=i;
        }
        if(selected<0)
        {
            object kind = Enum.Parse(assembly.GetType("UnityEditor.GameViewSizeType"),"FixedResolution");
            object size = Activator.CreateInstance(assembly.GetType("UnityEditor.GameViewSize"),flags,null,new object[]{kind,720,1280,"Scrap Factory Portrait"},null);
            group.GetType().GetMethod("AddCustomSize",flags).Invoke(group,new[]{size}); selected=count;
        }
        viewType.GetProperty("selectedSizeIndex",flags).SetValue(view,selected); view.Show();
    }
}
