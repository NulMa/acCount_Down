using System.Collections.Generic;
using System.IO;
using Xunit;

namespace AccountDown.Core.Tests
{
    /// <summary>
    /// L-01. Two jobs here: that the parser behaves, and — the one that actually stops
    /// bugs reaching players — that every id the game can display has copy behind it.
    /// </summary>
    public class LocParserTests
    {
        [Fact]
        public void ParsesKeyValuePairsSeparatedByTab()
        {
            var t = Loc.Parse("a.b\thello\nc.d\tworld");
            Assert.Equal("hello", t["a.b"]);
            Assert.Equal("world", t["c.d"]);
        }

        [Fact]
        public void IgnoresCommentsAndBlankLines()
        {
            var t = Loc.Parse("# a comment\n\n   \n  # indented comment\nk\tv\n");
            Assert.Single(t);
            Assert.Equal("v", t["k"]);
        }

        [Fact]
        public void KeepsTabsAndCommasInsideTheValue()
        {
            // Only the first tab separates; commas are why this is not a CSV.
            var t = Loc.Parse("k\tone, two, three");
            Assert.Equal("one, two, three", t["k"]);
        }

        [Fact]
        public void TurnsEscapedNewlinesIntoRealOnes()
        {
            var t = Loc.Parse("k\tline one\\nline two");
            Assert.Equal("line one\nline two", t["k"]);
        }

        [Fact]
        public void SkipsLinesWithNoSeparator()
        {
            var t = Loc.Parse("orphan line with no tab\nk\tv");
            Assert.Single(t);
            Assert.Equal("v", t["k"]);
        }

        [Fact]
        public void LaterDuplicateWins()
        {
            var t = Loc.Parse("k\tfirst\nk\tsecond");
            Assert.Equal("second", t["k"]);
        }

        [Fact]
        public void HandlesCarriageReturns()
        {
            var t = Loc.Parse("k\tv\r\nk2\tv2\r\n");
            Assert.Equal("v", t["k"]);
            Assert.Equal("v2", t["k2"]);
        }

        [Fact]
        public void EmptyInputIsAnEmptyTable()
        {
            Assert.Empty(Loc.Parse(null));
            Assert.Empty(Loc.Parse(""));
        }
    }

    public class LocLookupTests
    {
        [Fact]
        public void MissingKeyRendersAsAVisibleMarker()
        {
            Loc.Load("test", new Dictionary<string, string>());
            // Not empty and not an exception: a blank label reads as a layout bug and
            // gets ignored, "#ui.missing" does not.
            Assert.Equal("#ui.missing", Loc.T("ui.missing"));
            Loc.Clear();
        }

        [Fact]
        public void FormatsPositionalArguments()
        {
            Loc.Load("test", new Dictionary<string, string> { ["k"] = "패 {0}, 턴 {1}" });
            Assert.Equal("패 3, 턴 5", Loc.T("k", 3, 5));
            Loc.Clear();
        }

        [Fact]
        public void MalformedFormatStringDoesNotThrow()
        {
            // A translator typing a stray brace must not take the board down.
            Loc.Load("test", new Dictionary<string, string> { ["k"] = "broken {" });
            Assert.Equal("broken {", Loc.T("k", 1));
            Loc.Clear();
        }

        [Fact]
        public void LoadReplacesThePreviousTable()
        {
            Loc.Load("a", new Dictionary<string, string> { ["only.in.a"] = "x" });
            Loc.Load("b", new Dictionary<string, string> { ["only.in.b"] = "y" });

            Assert.Equal("b", Loc.Language);
            Assert.False(Loc.Has("only.in.a"));
            Assert.True(Loc.Has("only.in.b"));
            Loc.Clear();
        }
    }

    /// <summary>
    /// Coverage against the real ko.txt that ships in Assets/Resources/Localization.
    /// </summary>
    public class ShippingTableTests
    {
        private static Dictionary<string, string> Ko()
        {
            string path = Path.Combine(
                Path.GetDirectoryName(typeof(ShippingTableTests).Assembly.Location),
                "Localization", "ko.txt");
            Assert.True(File.Exists(path), $"shipping table not found at {path}");
            return Loc.Parse(File.ReadAllText(path));
        }

        [Fact]
        public void EveryCoreHasANameAndFlavor()
        {
            var table = Ko();
            var missing = new List<string>();

            foreach (ItemDefinition item in ItemLibrary.All)
            {
                if (!table.ContainsKey($"item.{item.Id}.name")) missing.Add($"item.{item.Id}.name");
                if (!table.ContainsKey($"item.{item.Id}.flavor")) missing.Add($"item.{item.Id}.flavor");
            }

            Assert.True(missing.Count == 0, "missing copy: " + string.Join(", ", missing));
        }

        [Fact]
        public void EveryStampHasAName()
        {
            var table = Ko();
            var missing = new List<string>();

            foreach (StampDefinition s in StampLibrary.All)
            {
                if (!table.ContainsKey($"stamp.{s.Id}.name")) missing.Add($"stamp.{s.Id}.name");
                if (!table.ContainsKey($"stamp.{s.Id}.desc")) missing.Add($"stamp.{s.Id}.desc");
            }

            Assert.True(missing.Count == 0, "missing copy: " + string.Join(", ", missing));
        }

        [Fact]
        public void NoStampCopyIsLeftBehindForARemovedStamp()
        {
            var orphans = new List<string>();
            foreach (string key in Ko().Keys)
            {
                if (!key.StartsWith("stamp.")) continue;
                string id = key.Substring("stamp.".Length);
                int dot = id.LastIndexOf('.');
                if (dot > 0) id = id.Substring(0, dot);
                if (StampLibrary.ById(id) == null) orphans.Add(key);
            }

            Assert.True(orphans.Count == 0, "copy for unknown stamps: " + string.Join(", ", orphans));
        }

        [Fact]
        public void EveryEventAndChoiceHasCopy()
        {
            var table = Ko();
            var missing = new List<string>();

            foreach (EventDefinition e in EventLibrary.All)
            {
                if (!table.ContainsKey($"event.{e.Id}.name")) missing.Add($"event.{e.Id}.name");
                if (!table.ContainsKey($"event.{e.Id}.flavor")) missing.Add($"event.{e.Id}.flavor");

                foreach (EventChoice c in new[] { e.A, e.B })
                {
                    Assert.NotNull(c);
                    Assert.False(string.IsNullOrEmpty(c.Key), $"event {e.Id} has a choice with no Key");
                    if (!table.ContainsKey(c.Key + ".label")) missing.Add(c.Key + ".label");
                    if (!table.ContainsKey(c.Key + ".detail")) missing.Add(c.Key + ".detail");
                }
            }

            Assert.True(missing.Count == 0, "missing copy: " + string.Join(", ", missing));
        }

        [Fact]
        public void ChoiceKeysMatchTheirEventId()
        {
            // Key is written out by hand, so a copy-paste slip would silently point a
            // choice at another event's copy.
            foreach (EventDefinition e in EventLibrary.All)
            {
                Assert.Equal($"event.{e.Id}.a", e.A.Key);
                Assert.Equal($"event.{e.Id}.b", e.B.Key);
            }
        }

        [Fact]
        public void DefinitionsResolveTheirTextOnceTheTableIsLoaded()
        {
            Loc.Load("ko", Ko());
            try
            {
                Assert.Equal("마이너스 통장", ItemLibrary.Overdraft.Name);
                Assert.Equal("적대적 입금", EventLibrary.HostileDeposit.Name);
                Assert.Equal("받는다", EventLibrary.HostileDeposit.A.Label);

                // Nothing anywhere should still be showing a missing-key marker.
                foreach (ItemDefinition item in ItemLibrary.All)
                {
                    Assert.DoesNotContain("#", item.Name);
                    Assert.DoesNotContain("#", item.Flavor);
                }
            }
            finally
            {
                Loc.Clear();
            }
        }

        /// <summary>
        /// Every Loc.T("...") key the UI code asks for must exist in the table.
        /// This is the test that pays for itself: extraction moves ~40 strings out of
        /// GameBoardView, and a single typo'd key is invisible until that exact screen
        /// shows "#ui.status.whatever" to a player.
        /// </summary>
        [Fact]
        public void EveryKeyRequestedByAppCodeExistsInTheTable()
        {
            var table = Ko();
            var missing = new List<string>();

            foreach ((string file, string key) in AppKeys())
                if (!table.ContainsKey(key)) missing.Add($"{key} ({file})");

            Assert.True(missing.Count == 0, "keys used in code but absent from ko.txt:\n  "
                                            + string.Join("\n  ", missing));
        }

        [Fact]
        public void AppCodeActuallyRequestsKeys()
        {
            // Guards the guard: if the source copy or the regex ever breaks, the test
            // above would pass vacuously while checking nothing.
            Assert.True(AppKeys().Count >= 30,
                $"only found {AppKeys().Count} key literals — is the AppSources copy working?");
        }

        [Fact]
        public void NoUiKeyInTheTableIsUnused()
        {
            // Copy left behind after a UI change. Not fatal, but it rots.
            var used = new HashSet<string>();
            foreach ((string _, string key) in AppKeys()) used.Add(key);

            var orphans = new List<string>();
            foreach (string key in Ko().Keys)
                if (key.StartsWith("ui.") && !used.Contains(key)) orphans.Add(key);

            Assert.True(orphans.Count == 0, "ui.* copy no longer referenced by code: "
                                            + string.Join(", ", orphans));
        }

        /// <summary>
        /// Every key the shipping game asks for — from App code and from the scenes.
        ///
        /// Code keys are matched on the literal's shape rather than at the `Loc.T("...")`
        /// call site: they also arrive through arrays (TutorialStepKeys) and through the
        /// second arm of a ternary (`Loc.T(won ? "a" : "b")`), and a call-site regex
        /// silently misses both — which would let the orphan check condemn keys in use.
        ///
        /// Scene keys come from LocalizedText, which serializes its key into the .unity
        /// YAML as `key: ui.something`. Reading the scenes as text keeps editor-authored
        /// labels under the same coverage as code.
        /// </summary>
        private static List<(string File, string Key)> AppKeys()
        {
            string dir = Path.Combine(
                Path.GetDirectoryName(typeof(ShippingTableTests).Assembly.Location), "AppSources");
            Assert.True(Directory.Exists(dir), $"App sources not copied to {dir}");

            var found = new List<(string, string)>();
            const string Shape = "(?:ui|item|event)\\.[a-z0-9_]+(?:\\.[a-z0-9_]+)*";
            var inCode = new System.Text.RegularExpressions.Regex("\"(" + Shape + ")\"");
            var inScene = new System.Text.RegularExpressions.Regex("\\bkey:\\s*(" + Shape + ")\\s*$",
                System.Text.RegularExpressions.RegexOptions.Multiline);

            foreach (string file in Directory.GetFiles(dir, "*.cs"))
                foreach (System.Text.RegularExpressions.Match m in inCode.Matches(File.ReadAllText(file)))
                    found.Add((Path.GetFileName(file), m.Groups[1].Value));

            foreach (string file in Directory.GetFiles(dir, "*.unity.txt"))
                foreach (System.Text.RegularExpressions.Match m in inScene.Matches(File.ReadAllText(file)))
                    found.Add((Path.GetFileName(file), m.Groups[1].Value));

            return found;
        }

        [Fact]
        public void ScenesContributeKeysToo()
        {
            // Guards the scene half of AppKeys the same way AppCodeActuallyRequestsKeys
            // guards the code half: if the .unity copy or the YAML regex breaks, the
            // coverage checks would pass while silently ignoring every authored label.
            int fromScenes = 0;
            foreach ((string file, string _) in AppKeys())
                if (file.EndsWith(".unity.txt")) fromScenes++;

            Assert.True(fromScenes >= 40,
                $"only {fromScenes} keys found in scenes — is the .unity copy or the regex broken?");
        }

        [Fact]
        public void TableHasNoStrayKeysForItemsThatNoLongerExist()
        {
            // Catches copy left behind when a core is renamed or removed.
            var table = Ko();
            var orphans = new List<string>();

            foreach (string key in table.Keys)
            {
                if (!key.StartsWith("item.")) continue;
                string id = key.Substring("item.".Length);
                int dot = id.LastIndexOf('.');
                if (dot > 0) id = id.Substring(0, dot);

                // Offerable, not All: the mystery envelope is deliberately outside the
                // core pool (it is what a roll draws *from*) but it still appears on the
                // table, so it still needs copy. Anything the player can be shown counts.
                bool known = false;
                foreach (ItemDefinition it in ItemLibrary.Offerable)
                    if (it.Id == id) { known = true; break; }
                if (!known) orphans.Add(key);
            }

            Assert.True(orphans.Count == 0, "copy for unknown cores: " + string.Join(", ", orphans));
        }
    }
}
