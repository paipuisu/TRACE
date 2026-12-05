using System.Collections.Generic;
using System.Linq;
using MazePuzzle;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class StageCatalogValidationTests
{
    [Test]
    public void EveryStageInCatalogIsValidAndSolvableByReferenceCode()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/MazePuzzle/Stages/Catalog.asset");
        Assert.That(catalog, Is.Not.Null, "Catalog.asset が見つかりません。");

        var folderStages = catalog.folders.SelectMany(folder => folder.stages).ToArray();
        Assert.That(folderStages.All(stage => stage), Is.True, "フォルダに参照切れのステージがあります。");
        Assert.That(catalog.stages, Is.EqualTo(folderStages), "フォルダと通し順が一致していません。");
        Assert.That(catalog.stages, Is.Not.Null.And.Not.Empty, "Catalog にステージが 1 件以上必要です。");

        var seenIds = new HashSet<string>();
        for (int i = 0; i < catalog.stages.Length; i++)
        {
            var stage = catalog.stages[i];
            string label = stage ? $"{stage.name} ({stage.stageId})" : $"index {i}";

            Assert.That(stage, Is.Not.Null, $"{label}: ステージ参照が null です。");
            Assert.That(string.IsNullOrWhiteSpace(stage.stageId), Is.False, $"{label}: stageId が空です。");
            Assert.That(seenIds.Add(stage.stageId), Is.True, $"{label}: stageId '{stage.stageId}' が重複しています。");
            Assert.That(string.IsNullOrWhiteSpace(stage.title), Is.False, $"{label}: title が空です。");
            Assert.That(string.IsNullOrWhiteSpace(stage.hint), Is.False, $"{label}: hint が空です。");
            Assert.That(string.IsNullOrWhiteSpace(stage.referenceCode), Is.False, $"{label}: referenceCode が空です。");
            Assert.That(stage.limit, Is.GreaterThan(0), $"{label}: limit は 1 以上にしてください。");
            Assert.That(stage.benchmark, Is.GreaterThan(0), $"{label}: benchmark は 1 以上にしてください。");
            Assert.That(stage.targetLines, Is.GreaterThanOrEqualTo(0), $"{label}: targetLines は 0 以上にしてください。");
            if (stage.targetLines > 0)
                Assert.That(stage.targetLines, Is.LessThan(stage.benchmark),
                    $"{label}: targetLines ({stage.targetLines}) は benchmark ({stage.benchmark}) 未満にしてください。");
            Assert.That(stage.cases, Is.Not.Null.And.Not.Empty, $"{label}: cases が空です。");
            Assert.That(stage.cases.Any(c => c != null && c.isPublic), Is.True, $"{label}: 公開ケースが 1 件以上必要です。");

            for (int c = 0; c < stage.cases.Length; c++)
            {
                var mazeCase = stage.cases[c];
                Assert.That(mazeCase, Is.Not.Null, $"{label} case[{c}]: null です。");
                Assert.That(mazeCase.layout, Is.Not.Null, $"{label} case[{c}]: layout が未設定です。");
                Assert.DoesNotThrow(() => mazeCase.Build(), $"{label} case[{c}] ({mazeCase.layout.name}): MazeLayout.Build() に失敗しました。");
            }

            var session = new StageSession(stage) { Source = stage.referenceCode };
            session.Run();
            Assert.That(session.Error, Is.Null, $"{label}: referenceCode に構文エラーがあります ({session.Error?.Message})。");

            int maxSteps = (stage.limit + 2) * stage.cases.Length;
            for (int step = 0; step < maxSteps && session.Mode == Mode.Run; step++)
                session.Advance();

            Assert.That(session.Mode, Is.EqualTo(Mode.Cleared),
                $"{label}: referenceCode で全ケースをクリアできませんでした (Mode={session.Mode}, CaseIndex={session.CaseIndex}, Result={session.Attempt?.Result})。");
            Assert.That(session.Passed, Is.EqualTo(stage.cases.Length), $"{label}: 全ケース通過していません。");
            Assert.That(session.Score, Is.LessThanOrEqualTo(stage.benchmark),
                $"{label}: referenceCode の行数 ({session.Score}) が benchmark ({stage.benchmark}) を超えています。");
        }
    }

    [TestCase("07", "if front == wall { if right != wall { turnRight } else { turnLeft } } else { goStraight }", 5)]
    [TestCase("08", "if right != wall { turnRight; goStraight } else { turnLeft }", 4)]
    [TestCase("09", "if front == wall { if flag == 0 { turnRight } else { turnLeft }; flag = 1 - flag }; goStraight", 6)]
    [TestCase("19", "if floor == green { mode = 1 } else if floor == yellow { mode = 0 }; if mode == 0 { if right != wall { turnRight; goStraight } else { turnLeft } } else { if left != wall { turnLeft; goStraight } else { turnRight } }", 13)]
    public void PublishedTargetLineCountsAreAchievable(string stageId, string source, int expected)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/MazePuzzle/Stages/Catalog.asset");
        Assert.That(catalog, Is.Not.Null);
        catalog.SyncStagesFromFolders();
        var stage = catalog.stages.Single(s => s.stageId == stageId);
        Assert.That(stage.targetLines, Is.EqualTo(expected));

        var session = new StageSession(stage) { Source = source };
        session.Run();
        Assert.That(session.Error, Is.Null);
        int maxSteps = (stage.limit + 2) * stage.cases.Length;
        for (int step = 0; step < maxSteps && session.Mode == Mode.Run; step++)
            session.Advance();
        Assert.That(session.Mode, Is.EqualTo(Mode.Cleared));
        Assert.That(session.Passed, Is.EqualTo(stage.cases.Length));
        Assert.That(session.Score, Is.EqualTo(expected));
    }

    [TestCase("16", "if right != wall { if floor == green { turnRight } } else if front == wall { turnLeft }; goStraight")]
    [TestCase("19", "if floor == green { mode = 1 } else if floor == yellow { mode = 0 }; if mode == 0 { if right != wall { turnRight } else if front == wall { turnLeft } } else { if left != wall { turnLeft } else if front == wall { turnRight } }; goStraight")]
    public void PublicCasesExposeKnownMisunderstandings(string stageId, string source)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/MazePuzzle/Stages/Catalog.asset");
        Assert.That(catalog, Is.Not.Null);
        catalog.SyncStagesFromFolders();
        var stage = catalog.stages.Single(s => s.stageId == stageId);
        var maze = stage.cases.First(c => c.isPublic).Build();
        var route = RouteAttempt.Reference(maze, PuzzleCompiler.Compile(stage.referenceCode), stage.limit);
        var attempt = new RouteAttempt(maze, PuzzleCompiler.Compile(source), stage.limit, route);
        for (int step = 0; step <= stage.limit && attempt.Result == Outcome.Running; step++)
            attempt.Advance();
        Assert.That(attempt.Result, Is.EqualTo(Outcome.Wall),
            "公開ケース1で、分岐の優先順位または行き止まり処理の誤解を発見できること。");
    }

    [Test]
    public void FoldersSyncStagesAndUnlockSequentiallyAcrossFolders()
    {
        var s1 = ScriptableObject.CreateInstance<PuzzleStage>();
        var s2 = ScriptableObject.CreateInstance<PuzzleStage>();
        var s3 = ScriptableObject.CreateInstance<PuzzleStage>();
        var catalog = ScriptableObject.CreateInstance<StageCatalog>();
        try
        {
            s1.stageId = "test-1";
            s2.stageId = "test-2";
            s3.stageId = "test-3";
            catalog.folders = new[]
            {
                new StageFolder { name = "folder 1", stages = new[] { s1, s2 } },
                new StageFolder { name = "folder 2", stages = new[] { s3 } },
                new StageFolder { name = "folder 3", stages = System.Array.Empty<PuzzleStage>() }
            };
            catalog.SyncStagesFromFolders();

            Assert.That(catalog.stages, Is.EqualTo(new[] { s1, s2, s3 }));
            Assert.That(catalog.GlobalStageIndex(1, 0), Is.EqualTo(2));
            Assert.That(catalog.FolderOfStage(s3), Is.EqualTo(1));

            Assert.That(catalog.FolderUnlocked(0, _ => false), Is.True);
            Assert.That(catalog.FolderUnlocked(1, _ => false), Is.False);
            Assert.That(catalog.FolderUnlocked(1, id => id == "test-1"), Is.False);
            Assert.That(catalog.FolderUnlocked(1, id => id == "test-1" || id == "test-2"), Is.True);
            Assert.That(catalog.FolderUnlocked(2, _ => true), Is.False, "空フォルダは未解放扱いにします。");
        }
        finally
        {
            Object.DestroyImmediate(s1);
            Object.DestroyImmediate(s2);
            Object.DestroyImmediate(s3);
            Object.DestroyImmediate(catalog);
        }
    }
}
