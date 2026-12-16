using System.IO;
using System.Xml;
using UnityEditor.Android;
using UnityEditor.XR.ARCore;



public sealed class ScrapFactoryAndroidManifest : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 10000;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        if (ARCoreSettings.GetOrCreateSettings().depth != ARCoreSettings.Requirement.Optional) return;
        string manifest = Path.Combine(path, "src/main/AndroidManifest.xml");
        if (!File.Exists(manifest)) return;
        var document = new XmlDocument();
        document.Load(manifest);
        const string android = "http://schemas.android.com/apk/res/android";
        var root = document.DocumentElement;
        if (root == null) return;
        for (int i = root.ChildNodes.Count - 1; i >= 0; i--)
        {
            if (root.ChildNodes[i] is XmlElement element && element.Name == "uses-feature"
                && element.GetAttribute("name", android) == "com.google.ar.core.depth")
                root.RemoveChild(element);
        }
        document.Save(manifest);
    }
}
