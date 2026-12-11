using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AnimeMaze.EditorTools
{
    /// <summary>
    /// Menu: Anime Maze > Build WebGL for Netlify.
    /// Produces a static folder (index.html + Build/ + TemplateData/) that can be dragged onto Netlify.
    /// Gzip + decompression fallback means it works without any special server headers.
    /// </summary>
    public static class WebGLNetlifyBuilder
    {
        public const string DefaultOutput = @"E:\claude downloads\XPARROW-Lost-Senpai-Netlify";
        const string ScenePath = "Assets/AnimeMaze/Scenes/AnimeMaze.unity";

        [MenuItem("Anime Maze/Build WebGL for Netlify")]
        public static void BuildMenu() => Build(DefaultOutput);

        public static void Build(string outDir)
        {
            string status = Path.Combine(Path.GetTempPath(), "animemaze_webgl_status.txt");
            File.WriteAllText(status, "BUILDING");

            PlayerSettings.productName = "XPARROW Lost Senpai";
            PlayerSettings.companyName = "XPARROW";
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.runInBackground = true;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.template = "APPLICATION:Default";
            PlayerSettings.stripEngineCode = true;
            UsePcQualityOnWebGL();

            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            string msg = s.result + " | size MB=" + (s.totalSize / 1048576f).ToString("0.0") + " | errors=" + s.totalErrors + " | time=" + s.totalTime;

            if (s.result == BuildResult.Succeeded)
            {
                MakeFullWindow(Path.Combine(outDir, "index.html"));
                File.WriteAllText(Path.Combine(outDir, "netlify.toml"),
                    "# Static Unity WebGL build - no build command needed.\n" +
                    "[build]\n  publish = \".\"\n\n" +
                    "[[headers]]\n  for = \"/Build/*\"\n  [headers.values]\n    Cache-Control = \"public, max-age=604800\"\n");
            }
            File.WriteAllText(status, msg);
            Debug.Log("[AnimeMaze] WebGL build: " + msg + " -> " + outDir);
        }

        public const string FullWindowCss =
            "<meta name=\"viewport\" content=\"width=device-width, height=device-height, initial-scale=1.0, user-scalable=no, shrink-to-fit=yes\">\n" +
            "<style id=\"xparrow-fullwindow\">html,body{margin:0;padding:0;width:100%;height:100%;overflow:hidden;background:#2a1838;touch-action:none}" +
            "#unity-container{position:fixed!important;left:0!important;top:0!important;width:100%!important;height:100%!important;transform:none!important}" +
            "#unity-canvas{width:100%!important;height:100%!important;display:block;outline:none}#unity-footer{display:none!important}</style>\n" +
            // give the game keyboard focus straight away (and after any click), so WASD works without clicking first
            // if a browser/iframe refuses mouse capture, fail quietly instead of Unity's "An error occurred" popup
            "<script>(function(){var o=Element.prototype.requestPointerLock;if(o){Element.prototype.requestPointerLock=function(a){try{var r=o.call(this,a);if(r&&r.catch)r.catch(function(){});return r;}catch(e){}};}})();</script>\n" +
            "<script>(function(){function f(){try{window.focus();var c=document.getElementById('unity-canvas');if(c){if(!c.hasAttribute('tabindex'))c.setAttribute('tabindex','-1');c.focus();}}catch(e){}}" +
            "window.addEventListener('load',function(){f();setTimeout(f,500);setTimeout(f,3000);});" +
            "document.addEventListener('pointerdown',f,true);window.addEventListener('focus',f);})();</script>\n";

        /// <summary>Make the game canvas fill the whole browser window (desktop and phones) instead of a fixed 1280x720 box.</summary>
        public static void MakeFullWindow(string indexPath)
        {
            if (!File.Exists(indexPath)) return;
            string html = File.ReadAllText(indexPath);
            if (html.Contains("xparrow-fullwindow")) return;
            html = html.Replace("</head>", FullWindowCss + "</head>");
            File.WriteAllText(indexPath, html);
        }

        /// <summary>The template defaults WebGL to the Mobile quality level; use the PC level so shadows/post match the editor.</summary>
        static void UsePcQualityOnWebGL()
        {
            var qs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (qs == null || qs.Length == 0) return;
            var so = new SerializedObject(qs[0]);
            var names = so.FindProperty("m_QualitySettings");
            int pc = -1;
            for (int i = 0; i < names.arraySize; i++)
                if (names.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == "PC") pc = i;
            var map = so.FindProperty("m_PerPlatformDefaultQuality");
            if (pc < 0 || map == null) return;
            for (int i = 0; i < map.arraySize; i++)
            {
                var e = map.GetArrayElementAtIndex(i);
                if (e.FindPropertyRelative("first").stringValue == "WebGL") e.FindPropertyRelative("second").intValue = pc;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
