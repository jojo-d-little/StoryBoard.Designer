# Carry Object fixture for Portal Session 08

`CarryRoundTrip.sbe.json` and its sibling folders form a retained Designer project. The room contains one dedicated `CarryObject` action with actor and item overrides omitted. The global Carrier object is the configured player and an inventory container. Its unrotated logical footprint is 40×40 px: **Right hand** is authored at `(0,0)` (top-left), **Left hand** at `(20,20)` (center), and **Back** at `(0,-8)`. The open-ended shared direction list is **Forward**, **Down**, and **Up**. Its two grip records also demonstrate `(0,0)` and `(20,20)` on a 40×40 footprint. The selected point elevation is 30 px and selected grip elevation is 10 px; elevations remain separate from room-plane Y. The fixture includes the clean runtime export produced by the round-trip test.

## Reproduction recipe

1. Open `CarryRoundTrip.sbe.json` in StoryBoard Designer.
2. Open the `Carrier` object's **Manage Appearance** dialog, then open the full **Object Visual Guide**. On its right side, choose **Grip Attachments**. Inspect **Right hand**, **Left hand**, and **Back** under **Actor Attachments**, and the **Forward**, **Down**, and **Up** direction records. Select a point and click its position on the preview; inspect **Item Grips** for the grip definitions. Point and grip X/Y are pixels from the top-left of each unrotated logical footprint; X increases right and Y down. On a 40×40 footprint, `(0,0)` is top-left and `(20,20)` is center. Clicks on rotated objects map back to those unrotated coordinates. Elevation is a separate pixel offset above the member base; directions are degrees.
3. Edit the room's **Carry item** action. Confirm the actor and item overrides are blank, while the required point and direction resolve to `Right hand` and `Forward`.
4. Save, close, and reopen the project. Confirm all three named points, all three directions, both grips, the selected attachment, and the omitted optional overrides persist.
5. Clone the action and confirm the clone retains those same values. Save and export; the runtime action should omit `actor` and `item` and contain `carryAttachment`.
6. For chooser coverage, use `isCurrentlyBeingCarried` as a read-only property source in an image variant chooser. Engine Configuration supplies that property definition.

The fixture is retained for Portal Session 08. It is generated and checked by `CarryObject_SaveReopenCloneAndExport_PreservesOmittedOverridesAndRequiredAttachment`.
