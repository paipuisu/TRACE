using System.Collections.Generic;
using System.Linq;
using MazePuzzle;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

public sealed class MazeAuthoringTests
{
    // Each row is one authored corridor polyline from the original specification.
    [TestCase("01_Public1", "00 01 02 03")]
    [TestCase("01_Hidden1", "00 10 20 30 40")]
    [TestCase("02_Public1", "00 01 02 12 22")]
    [TestCase("02_Public2", "00 01 11 21;01 02 12 22 21")]
    [TestCase("02_Hidden1", "02 12 22 32 31 30;32 42")]
    public void EveryDirectedEdgeMatchesSpecification(string name,string paths)
    {
        var board = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/MazePuzzle/Stages/Folder01/Stage{name.Substring(0, 2)}/{name}.prefab").GetComponent<MazeLayout>().Build();
        var cells = new HashSet<Cell>();
        var edges = new HashSet<(Cell,Cell)>();
        foreach (var path in paths.Split(';'))
        {
            var points = path.Split(' ').Select(p => new Cell(p[0] - '0',p[1] - '0')).ToArray();
            cells.UnionWith(points);
            for (int i=1; i<points.Length; i++)
            {
                edges.Add((points[i-1],points[i]));
                edges.Add((points[i],points[i-1]));
            }
        }
        CollectionAssert.AreEquivalent(cells, board.Cells);
        foreach (var c in cells)
            for (int i=0; i<4; i++)
                Assert.That(board.Open(c,(Heading)i), Is.EqualTo(edges.Contains((c,c.Neighbor((Heading)i)))));
    }

    [Test]
    public void AuthorCanAddACaseAndChangeThemeWithoutChangingRules()
    {
        var root = PrefabUtility.LoadPrefabContents("Assets/MazePuzzle/Stages/Folder01/Stage02/02_Public2.prefab");
        var layout = root.GetComponent<MazeLayout>();
        var theme = Object.Instantiate(layout.theme);
        var stage = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PuzzleStage>("Assets/MazePuzzle/Stages/Folder01/Stage02/Stage02.asset"));
        try
        {
            var middle = new Cell(1,1);
            var layer = layout.WallAt(middle,Heading.North,out var edge);
            Assert.That(layout.WallAt(new Cell(1,2),Heading.South,out var other),Is.SameAs(layer));
            Assert.That(other,Is.EqualTo(edge));
            Assert.That(layer.HasTile(edge));
            layout.theme = theme;
            theme.gap = .12f;
            layout.RefreshAppearance();
            var width = layer.GetTransformMatrix(edge).MultiplyVector(Vector3.right).magnitude * theme.horizontalWall.bounds.size.x;
            Assert.That(width,Is.EqualTo(.88f).Within(.001f));
            Assert.That(layout.Build().Open(middle,Heading.North),Is.False);
            layer.SetTile(edge,null);
            Assert.That(layout.Build().Open(middle,Heading.North));
            Assert.That(layout.Build().Open(new Cell(1,2),Heading.South));
            layer.SetTile(edge,layout.brush);
            var exterior = layout.WallAt(new Cell(0,0),Heading.West,out var rim);
            exterior.SetTile(rim,null);
            layout.CompletePerimeter();
            Assert.That(exterior.HasTile(rim));
            Assert.That(layer.HasTile(edge));
            var extension = new Cell(3,1);
            layout.floor.SetTile(MazeLayout.Index(extension),layout.brush);
            layout.WallAt(new Cell(2,1), Heading.East, out var door).SetTile(door,null);
            layout.goal.localPosition = MazeLayout.Center(extension);
            layout.CompletePerimeter();
            stage.cases = stage.cases.Concat(new[] {new MazeCase {label="追加ケース",layout=layout}}).ToArray();
            var session = new StageSession(stage) { Source = stage.referenceCode };
            session.Run();
            for (int i=0; i<64 && session.Mode == Mode.Run; i++) session.Advance();
            Assert.That(session.Passed,Is.EqualTo(4));
            Assert.That(session.Attempt.Last.Position,Is.EqualTo(extension));
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
            Object.DestroyImmediate(stage);
            Object.DestroyImmediate(theme);
        }
    }
}
