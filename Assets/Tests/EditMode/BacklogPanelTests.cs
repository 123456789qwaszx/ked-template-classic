using System.Linq;
using Ked.Samples.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Classic.Tests
{
    public sealed class BacklogPanelTests
    {
        [Test]
        public void ReusedRowHidesJumpWithoutHidingVoiceOrText()
        {
            var canvas = Object.Instantiate(Resources.Load<GameObject>("KedUI/KedUICanvas"));
            try
            {
                var panel = canvas.GetComponentInChildren<BacklogPanel>(true);
                panel.EnsureInitialized();
                var model = new BacklogRow.Model { Speaker = "서리", Text = "여기까지.", CanJump = true };
                panel.Present(new[] { model });
                var row = panel.GetComponentsInChildren<BacklogRow>(true).Single(r => r.name == "LogRow_0");
                var jump = row.GetComponentsInChildren<Button>(true).Single(b => b.name == "RowJump");
                var slot = row.GetComponentsInChildren<CanvasGroup>(true).Single(g => g.name == "RowVoiceSlot");
                Assert.IsTrue(jump.gameObject.activeSelf);
                Assert.IsFalse(slot.blocksRaycasts);

                model.CanJump = false;
                model.HasVoice = true;
                panel.SetHint(string.Empty);
                panel.Present(new[] { model });
                Assert.IsFalse(jump.gameObject.activeSelf);
                Assert.IsTrue(slot.interactable && slot.blocksRaycasts);
                Assert.AreEqual(1f, slot.alpha);
                Assert.AreEqual(model.Speaker, row.SpeakerText.text);
                Assert.AreEqual(model.Text, row.BodyText.text);
                Assert.IsEmpty(panel.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "BacklogHint").text);

                panel.Present(System.Array.Empty<BacklogRow.Model>());
                Assert.IsFalse(row.gameObject.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }
    }
}
