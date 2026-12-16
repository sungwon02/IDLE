using System.IO;
using System.Linq;
using IdleGame.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IdleGame.EditorTools
{
    /// <summary>
    /// 프로젝트 자동 설정 (사용자가 에디터에서 손으로 할 일이 없게, D36).
    /// 1) Art/(아트 원본 결과물)의 시트·메타데이터를 Assets/_Game/Resources/Art로 복사
    /// 2) Main 씬 생성 (카메라 + GameRoot) → 빌드 씬 목록에 등록
    /// 3) 세로 화면 고정
    /// 명령줄: Unity -batchmode -quit -projectPath Game -executeMethod IdleGame.EditorTools.ProjectSetup.Run
    /// 메뉴: IdleGame → Setup Project
    /// </summary>
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/_Game/Scenes/Main.unity";

        static readonly (string from, string to, string[] patterns)[] ArtCopies =
        {
            ("Art/hero", "Assets/_Game/Resources/Art/Hero", new[] { "hero_v2_anim_sheet.png", "hero_v2_anim.json" }),
            ("Art/monsters", "Assets/_Game/Resources/Art/Monsters", new[] { "*_anim_sheet.png", "monsters_anim.json" }),
            ("Art/bosses", "Assets/_Game/Resources/Art/Bosses", new[] { "*_anim_sheet.png", "bosses_anim.json" }),
            ("Art/ui", "Assets/_Game/Resources/Art/UI", new[] { "*.png", "ui_atlas.json" }),   // UI 키트 (Tools/pixel/ui_v1.py)
            ("Art/backgrounds", "Assets/_Game/Resources/Art/Backgrounds", new[] { "*.png", "backgrounds.json" }),   // 전투 배경 (bg_v1.py)
        };

        [MenuItem("IdleGame/Setup Project")]
        public static void Run()
        {
            SyncArt();
            CreateMainScene();
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            Debug.Log("[ProjectSetup] 완료");
        }

        [MenuItem("IdleGame/Sync Art")]
        public static void SyncArt()
        {
            string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            int copied = 0;
            foreach (var (from, to, patterns) in ArtCopies)
            {
                string src = Path.Combine(repoRoot, from);
                if (!Directory.Exists(src))
                {
                    Debug.LogWarning("[ProjectSetup] 그림 폴더 없음 (건너뜀): " + from);
                    continue;
                }
                string dst = Path.GetFullPath(Path.Combine(Application.dataPath, "..", to));
                Directory.CreateDirectory(dst);
                foreach (string pattern in patterns)
                {
                    foreach (string file in Directory.GetFiles(src, pattern))
                    {
                        string target = Path.Combine(dst, Path.GetFileName(file));
                        if (File.Exists(target) && File.ReadAllBytes(target).SequenceEqual(File.ReadAllBytes(file))) continue;
                        File.Copy(file, target, true);
                        copied++;
                    }
                }
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            // 가져오기 설정(ArtImportSettings)을 확실히 적용
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Game/Resources/Art" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (ti.filterMode != FilterMode.Point || ti.textureCompression != TextureImporterCompression.Uncompressed
                    || ti.spritePixelsPerUnit != 32 || ti.mipmapEnabled)
                {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }
            }
            Debug.Log($"[ProjectSetup] 그림 복사 {copied}개");
        }

        [MenuItem("IdleGame/Create Main Scene")]
        public static void CreateMainScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Application.dataPath, "..", ScenePath)));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 13.3f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(24, 27, 38, 255);
            cam.transform.position = new Vector3(6f, 13f, -10f);

            new GameObject("GameRoot").AddComponent<GameRoot>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("[ProjectSetup] 씬 생성: " + ScenePath);
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
        }
    }
}
