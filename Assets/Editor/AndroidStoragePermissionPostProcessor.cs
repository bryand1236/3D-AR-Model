#if UNITY_EDITOR && UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;

public class AndroidStoragePermissionPostProcessor : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 99;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
        if (!File.Exists(manifestPath))
        {
            return;
        }

        XmlDocument doc = new XmlDocument();
        doc.Load(manifestPath);

        XmlNode manifestNode = doc.SelectSingleNode("/manifest");
        if (manifestNode == null) return;

        string androidNs = "http://schemas.android.com/apk/res/android";

        EnsurePermission(doc, manifestNode, androidNs, "android.permission.READ_MEDIA_IMAGES", null);
        EnsurePermission(doc, manifestNode, androidNs, "android.permission.READ_MEDIA_VIDEO", null);
        EnsurePermission(doc, manifestNode, androidNs, "android.permission.READ_EXTERNAL_STORAGE", "32");
        EnsurePermission(doc, manifestNode, androidNs, "android.permission.WRITE_EXTERNAL_STORAGE", "32");

        doc.Save(manifestPath);
    }

    private static void EnsurePermission(XmlDocument doc, XmlNode manifestNode, string androidNs, string permissionName, string maxSdkVersion)
    {
        foreach (XmlNode child in manifestNode.ChildNodes)
        {
            if (child.Name == "uses-permission" && child.Attributes != null)
            {
                XmlAttribute nameAttr = child.Attributes["name", androidNs];
                if (nameAttr != null && nameAttr.Value == permissionName)
                {
                    return;
                }
            }
        }

        XmlElement perm = doc.CreateElement("uses-permission");
        XmlAttribute name = doc.CreateAttribute("android", "name", androidNs);
        name.Value = permissionName;
        perm.Attributes.Append(name);

        if (!string.IsNullOrEmpty(maxSdkVersion))
        {
            XmlAttribute maxSdk = doc.CreateAttribute("android", "maxSdkVersion", androidNs);
            maxSdk.Value = maxSdkVersion;
            perm.Attributes.Append(maxSdk);
        }

        manifestNode.AppendChild(perm);
    }
}
#endif
