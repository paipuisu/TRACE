using System.Linq;
using MazePuzzle;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class TitleSceneAuthoringTests
{
    private const string ScenePath = "Assets/Scenes/Title.unity";
    private const string AnimationFolder = "Assets/MazePuzzle/Art/UI/Animations";

    [Test]
    public void TitleOverlayUsesTheTraceLogoSprite()
    {
        var scene = OpenTitle(out bool opened);
        try
        {
            var logo = FindTitle(scene).titleOverlay.Find("TRACE Logo").GetComponent<Image>();
            Assert.That(logo, Is.Not.Null);
            Assert.That(logo.sprite, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(logo.sprite),
                Is.EqualTo("Assets/MazePuzzle/Art/UI/trace_logo.png"));
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }

    [Test]
    public void StartupAudioUsesTheAssignedClipWithoutPlayingOnAwake()
    {
        var scene = OpenTitle(out bool opened);
        try
        {
            var title = FindTitle(scene);
            var audio = title.GetComponent<AudioSource>();
            Assert.That(audio, Is.Not.Null);
            Assert.That(title.startupAudio, Is.EqualTo(audio));
            Assert.That(AssetDatabase.GetAssetPath(audio.clip),
                Is.EqualTo("Assets/MazePuzzle/Audio/SE_pc_start.aiff"));
            Assert.That(audio.playOnAwake, Is.False);
            Assert.That(audio.loop, Is.False);
            Assert.That(audio.spatialBlend, Is.Zero);
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }

    [Test]
    public void WelcomeSpinnerLoopsThroughTwelveSpritesInUnscaledTime()
    {
        var scene = OpenTitle(out bool opened);
        try
        {
            var title = FindTitle(scene);
            Assert.That(title.welcomePanel.activeSelf, Is.False);
            var spinner = title.welcomePanel.transform.Find("Spinner");
            var image = spinner.GetComponent<Image>();
            var animator = spinner.GetComponent<Animator>();
            Assert.That(image, Is.Not.Null);
            Assert.That(animator, Is.Not.Null);
            Assert.That(animator.updateMode, Is.EqualTo(AnimatorUpdateMode.UnscaledTime));
            Assert.That(AssetDatabase.GetAssetPath(animator.runtimeAnimatorController),
                Is.EqualTo($"{AnimationFolder}/WelcomeSpinner.controller"));

            var clip = animator.runtimeAnimatorController.animationClips.Single();
            Assert.That(AssetDatabase.GetAssetPath(clip), Is.EqualTo($"{AnimationFolder}/WelcomeSpinner.anim"));
            Assert.That(clip.isLooping, Is.True);
            Assert.That(clip.length, Is.EqualTo(0.75f).Within(0.0001f));
            var binding = AnimationUtility.GetObjectReferenceCurveBindings(clip).Single();
            Assert.That(binding.type, Is.EqualTo(typeof(Image)));
            Assert.That(binding.propertyName, Is.EqualTo("m_Sprite"));
            Assert.That(binding.path, Is.Empty);
            var frames = AnimationUtility.GetObjectReferenceCurve(clip, binding);
            Assert.That(frames.Length, Is.EqualTo(12));
            Assert.That(frames[0].value, Is.EqualTo(image.sprite));
            for (int i = 0; i < frames.Length; i++)
            {
                Assert.That(frames[i].time, Is.EqualTo(i / 16f));
                Assert.That(frames[i].value, Is.TypeOf<Sprite>());
            }
            Assert.That(frames.Select(frame => frame.value).Distinct().Count(), Is.EqualTo(12));
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static Scene OpenTitle(out bool opened)
    {
        var scene = SceneManager.GetSceneByPath(ScenePath);
        opened = !scene.isLoaded;
        return opened ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive) : scene;
    }

    private static TitleView FindTitle(Scene scene) =>
        scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TitleView>()).Single();
}
