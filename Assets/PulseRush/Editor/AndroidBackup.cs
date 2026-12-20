#if UNITY_ANDROID
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;
using UnityEditor.Build;

namespace PulseRush.Editor
{
    public sealed class AndroidBackup : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string unityLibrary)
        {
            string main = Path.GetFullPath(Path.Combine(unityLibrary, "..", "launcher", "src", "main"));
            string manifest = Path.Combine(main, "AndroidManifest.xml");
            if (!File.Exists(manifest))
                throw new BuildFailedException("Could not find the Unity 6 launcher manifest for backup configuration.");

            string xml = Path.Combine(main, "res", "xml");
            Directory.CreateDirectory(xml);
            const string source = "Assets/PulseRush/Editor/Templates";
            File.Copy(Path.Combine(source, "pulse_backup.xml"), Path.Combine(xml, "pulse_backup.xml"), true);
            File.Copy(Path.Combine(source, "pulse_data_extraction.xml"), Path.Combine(xml, "pulse_data_extraction.xml"), true);
            var document = XDocument.Load(manifest);
            XNamespace android = "http://schemas.android.com/apk/res/android";
            XNamespace tools = "http://schemas.android.com/tools";
            var root = document.Root;
            var app = root?.Element("application");
            if (app == null) throw new BuildFailedException("The launcher manifest has no application element.");
            root.SetAttributeValue(XNamespace.Xmlns + "tools", tools.NamespaceName);
            root.SetAttributeValue(android + "installLocation", "internalOnly");
            app.SetAttributeValue(android + "appCategory", "game");
            app.SetAttributeValue(android + "allowBackup", "true");
            app.SetAttributeValue(android + "fullBackupContent", "@xml/pulse_backup");
            app.SetAttributeValue(android + "dataExtractionRules", "@xml/pulse_data_extraction");
            app.SetAttributeValue(tools + "replace", "android:allowBackup,android:fullBackupContent,android:dataExtractionRules");
            NamedElement(app, "meta-data", android, "com.google.android.gms.ads.DELAY_APP_MEASUREMENT_INIT")
                .SetAttributeValue(android + "value", "true");
            NamedElement(root, "uses-permission", android, "android.permission.INTERNET");
            NamedElement(root, "uses-permission", android, "com.google.android.gms.permission.AD_ID")
                .SetAttributeValue(tools + "node", "remove");
            document.Save(manifest);
        }

        static XElement NamedElement(XElement parent, string type, XNamespace android, string name)
        {
            var item = parent.Elements(type).FirstOrDefault(element => (string)element.Attribute(android + "name") == name);
            if (item != null) return item;
            item = new XElement(type, new XAttribute(android + "name", name));
            if (type == "uses-permission") parent.AddFirst(item);
            else parent.Add(item);
            return item;
        }
    }
}
#endif
