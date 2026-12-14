using TempStabilizer.Buildings;
using TempStabilizer.Core;
using UnityEngine;
using Verse;

namespace TempStabilizer.UI
{
  /// <summary>
  /// Modal dialog for setting a room's target temperature while keeping the
  /// game forcibly paused until the Close button is clicked.
  /// </summary>
  public sealed class Dialog_SetRoomTemperature : Window
  {
    private const float RowHeight = 32f;
    private const float StepButtonWidth = 44f;
    private const float InputWidth = 108f;
    private const float ActionButtonWidth = 112f;
    private const float Spacing = 6f;

    private readonly IReadOnlyList<CompTempStabilizer> _targets;
    private readonly SetTemperatureDialogModel _model;

    /// <summary>
    /// Initializes a new Set Temperature dialog bound to one or more stabilizers.
    /// </summary>
    /// <param name="primary">Primary inspected stabilizer.</param>
    /// <param name="targets">All stabilizers to update on confirmation.</param>
    public Dialog_SetRoomTemperature(
      CompTempStabilizer primary,
      IReadOnlyList<CompTempStabilizer> targets)
    {
      _targets = targets;
      _model = new SetTemperatureDialogModel(
        primary.TargetTemperature,
        primary.Props.ToConfig());

      forcePause = true;
      absorbInputAroundWindow = true;
      closeOnClickedOutside = false;
      closeOnCancel = false;
      closeOnAccept = false;
      doCloseX = false;
      doCloseButton = false;
      draggable = true;
      onlyOneOfTypeAllowed = true;
    }

    /// <summary>
    /// Gets the fixed window dimensions for the dialog.
    /// </summary>
    public override Vector2 InitialSize => new Vector2(360f, 168f);

    /// <summary>
    /// Suppresses Cancel/Esc closing so only the Close button exits and unpauses.
    /// </summary>
    public override void OnCancelKeyPressed()
    {
    }

    /// <summary>
    /// Suppresses Accept/Enter closing so only the Close button confirms and exits.
    /// </summary>
    public override void OnAcceptKeyPressed()
    {
    }

    /// <summary>
    /// Renders the Set Temperature title, step/input row, and Close/Reset row.
    /// </summary>
    /// <param name="inRect">Available inner window rectangle.</param>
    public override void DoWindowContents(Rect inRect)
    {
      Text.Font = GameFont.Medium;
      Text.Anchor = TextAnchor.MiddleCenter;
      var titleRect = new Rect(inRect.x, inRect.y, inRect.width, 32f);
      Widgets.Label(titleRect, "TempStabilizer_DialogTitle".Translate());

      Text.Font = GameFont.Small;
      Text.Anchor = TextAnchor.MiddleCenter;

      float totalMiddleWidth =
        StepButtonWidth * 4f + InputWidth + Spacing * 4f;
      float startX = inRect.x + (inRect.width - totalMiddleWidth) * 0.5f;
      float middleY = titleRect.yMax + 14f;

      float x = startX;
      if (Widgets.ButtonText(
          new Rect(x, middleY, StepButtonWidth, RowHeight),
          "-10")) {
        _model.ApplyStep(-10);
      }
      x += StepButtonWidth + Spacing;

      if (Widgets.ButtonText(
          new Rect(x, middleY, StepButtonWidth, RowHeight),
          "-1")) {
        _model.ApplyStep(-1);
      }
      x += StepButtonWidth + Spacing;

      var inputRect = new Rect(x, middleY, InputWidth, RowHeight);
      string edited = Widgets.TextField(inputRect, _model.InputBuffer);
      if (edited != _model.InputBuffer) {
        _model.UpdateBuffer(edited);
      }
      x += InputWidth + Spacing;

      if (Widgets.ButtonText(
          new Rect(x, middleY, StepButtonWidth, RowHeight),
          "+1")) {
        _model.ApplyStep(1);
      }
      x += StepButtonWidth + Spacing;

      if (Widgets.ButtonText(
          new Rect(x, middleY, StepButtonWidth, RowHeight),
          "+10")) {
        _model.ApplyStep(10);
      }

      float bottomY = middleY + RowHeight + 16f;
      float totalBottomWidth = ActionButtonWidth * 2f + 12f;
      float bottomX = inRect.x + (inRect.width - totalBottomWidth) * 0.5f;

      if (Widgets.ButtonText(
          new Rect(bottomX, bottomY, ActionButtonWidth, RowHeight),
          "TempStabilizer_DialogClose".Translate())) {
        ConfirmAndClose();
      }

      if (Widgets.ButtonText(
          new Rect(
            bottomX + ActionButtonWidth + 12f,
            bottomY,
            ActionButtonWidth,
            RowHeight),
          "TempStabilizer_DialogReset".Translate())) {
        _model.Reset();
      }

      Text.Anchor = TextAnchor.UpperLeft;
    }

    private void ConfirmAndClose()
    {
      float confirmed = _model.Confirm();
      HashSet<int>? updatedRoomIds = _targets.Count > 1
        ? new HashSet<int>()
        : null;

      for (int i = 0; i < _targets.Count; i++) {
        CompTempStabilizer target = _targets[i];
        if (updatedRoomIds != null) {
          Room? room = target.GetCurrentIndoorRoom();
          if (room != null && !updatedRoomIds.Add(room.ID)) {
            continue;
          }
        }
        target.SetTargetTemperatureFromUI(confirmed);
      }
      Close();
    }
  }
}
