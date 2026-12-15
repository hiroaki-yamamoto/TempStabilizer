using System.Xml.Linq;
using Xunit;

namespace TempStabilizer.Tests
{
  public sealed class BuildingDefinitionsTests
  {
    private static string FindModRoot()
    {
      DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
      while (dir != null) {
        string candidate = Path.Combine(
          dir.FullName,
          "1.7",
          "Defs",
          "ThingDefs_Buildings",
          "Buildings_TempStabilizer.xml");
        if (File.Exists(candidate)) {
          return dir.FullName;
        }
        dir = dir.Parent;
      }
      throw new DirectoryNotFoundException(
        "Could not locate mod root containing Buildings_TempStabilizer.xml.");
    }

    private static XDocument LoadBuildingDefs(out string modRoot)
    {
      modRoot = FindModRoot();
      string xmlPath = Path.Combine(
        modRoot,
        "1.7",
        "Defs",
        "ThingDefs_Buildings",
        "Buildings_TempStabilizer.xml");
      return XDocument.Load(xmlPath);
    }

    private static XElement GetThingDefByName(XDocument doc, string nameAttr)
    {
      return doc.Root!
        .Elements("ThingDef")
        .Single(e => (string?)e.Attribute("Name") == nameAttr);
    }

    private static XElement GetThingDefByDefName(XDocument doc, string defName)
    {
      return doc.Root!
        .Elements("ThingDef")
        .Single(e => (string?)e.Element("defName") == defName);
    }

    [Fact]
    public void TempStabilizerBase_EnforcesIndoorPlaceWorkerAndIgnoresTerrain()
    {
      XDocument doc = LoadBuildingDefs(out _);
      XElement baseDef = GetThingDefByName(doc, "TempStabilizer_Base");

      XElement? terrain = baseDef.Element("terrainAffordanceNeeded");
      Assert.NotNull(terrain);
      Assert.Equal("False", (string?)terrain.Attribute("Inherit"));

      string[] placeWorkers = baseDef
        .Element("placeWorkers")!
        .Elements("li")
        .Select(x => x.Value.Trim())
        .ToArray();
      Assert.Contains(
        "TempStabilizer.PlaceWorkers.PlaceWorker_TempStabilizer",
        placeWorkers);
    }

    [Fact]
    public void TempStabilizerWall_RequiresWallAttachmentInAdditionToBase()
    {
      XDocument doc = LoadBuildingDefs(out _);
      XElement wallDef = GetThingDefByDefName(doc, "TempStabilizer_Wall");

      Assert.Equal(
        "TempStabilizer_Base",
        (string?)wallDef.Attribute("ParentName"));
      Assert.Equal("Standable", (string?)wallDef.Element("passability"));
      Assert.Equal("0", (string?)wallDef.Element("pathCost"));

      XElement building = wallDef.Element("building")!;
      Assert.Equal("false", (string?)building.Element("isEdifice"));
      Assert.Equal("true", (string?)building.Element("isAttachment"));

      XElement? placeWorkers = wallDef.Element("placeWorkers");
      Assert.NotNull(placeWorkers);
      Assert.Null(placeWorkers.Attribute("Inherit"));
      string[] workerNames = placeWorkers
        .Elements("li")
        .Select(x => x.Value.Trim())
        .ToArray();
      Assert.Contains("Placeworker_AttachedToWall", workerNames);
    }

    [Theory]
    [InlineData("TempStabilizer_Stand")]
    [InlineData("TempStabilizer_Floor")]
    public void NonWallVariants_DoNotRequireWallAttachment(string defName)
    {
      XDocument doc = LoadBuildingDefs(out _);
      XElement def = GetThingDefByDefName(doc, defName);

      Assert.Equal(
        "TempStabilizer_Base",
        (string?)def.Attribute("ParentName"));

      XElement? building = def.Element("building");
      Assert.NotEqual(
        "true",
        (string?)building?.Element("isAttachment"));

      string[] workerNames = def
        .Element("placeWorkers")
        ?.Elements("li")
        .Select(x => x.Value.Trim())
        .ToArray() ?? Array.Empty<string>();
      Assert.DoesNotContain("Placeworker_AttachedToWall", workerNames);
    }

    [Fact]
    public void TempStabilizerWall_HasAllDirectionalTexturesAndMasks()
    {
      _ = LoadBuildingDefs(out string modRoot);
      string texDir = Path.Combine(
        modRoot,
        "Textures",
        "Things",
        "Building",
        "TempStabilizer");

      string[] directions = { "north", "east", "south", "west" };
      string[] variants = { "TempStabilizer_Wall", "TempStabilizer_Wall_Disabled" };
      string[] masks = { "", "m" };

      foreach (string variant in variants) {
        foreach (string dir in directions) {
          foreach (string mask in masks) {
            string filePath = Path.Combine(
              texDir,
              $"{variant}_{dir}{mask}.png");
            Assert.True(
              File.Exists(filePath),
              $"Missing texture: {filePath}");
          }
        }
      }
    }

    [Theory]
    [InlineData("English")]
    [InlineData("Japanese")]
    [InlineData("ChineseTraditional")]
    public void KeyedTranslations_ContainRegionResetLetterKeys(string language)
    {
      _ = LoadBuildingDefs(out string modRoot);
      string keysPath = Path.Combine(
        modRoot,
        "Languages",
        language,
        "Keyed",
        "TempStabilizer_Keys.xml");
      Assert.True(File.Exists(keysPath), $"Missing keys file: {keysPath}");

      XDocument doc = XDocument.Load(keysPath);
      XElement root = doc.Root!;
      Assert.NotNull(root.Element("TempStabilizer_ResetLetterLabel"));
      Assert.NotNull(root.Element("TempStabilizer_ResetLetterText"));
      Assert.NotNull(root.Element("TempStabilizer_ResetLetterBuildingEntry"));
    }

    [Theory]
    [InlineData("English", "Apply")]
    [InlineData("Japanese", "適用")]
    [InlineData("ChineseTraditional", "套用")]
    public void KeyedTranslations_ContainSetTemperatureDialogApplyKey(
      string language,
      string expectedApplyLabel)
    {
      _ = LoadBuildingDefs(out string modRoot);
      string keysPath = Path.Combine(
        modRoot,
        "Languages",
        language,
        "Keyed",
        "TempStabilizer_Keys.xml");
      Assert.True(File.Exists(keysPath), $"Missing keys file: {keysPath}");

      XDocument doc = XDocument.Load(keysPath);
      XElement root = doc.Root!;
      Assert.NotNull(root.Element("TempStabilizer_DialogTitle"));
      Assert.NotNull(root.Element("TempStabilizer_DialogReset"));
      Assert.Null(root.Element("TempStabilizer_DialogClose"));

      XElement? applyElement = root.Element("TempStabilizer_DialogApply");
      Assert.NotNull(applyElement);
      Assert.Equal(expectedApplyLabel, applyElement.Value);
    }
  }
}
