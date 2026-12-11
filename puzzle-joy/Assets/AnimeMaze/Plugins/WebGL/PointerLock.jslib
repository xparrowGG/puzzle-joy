// Tells the game whether the browser has really captured the mouse (Pointer Lock).
// Unity's Cursor.lockState already says "Locked" before the player has clicked, so we ask the page directly.
mergeInto(LibraryManager.library, {
  AnimeMaze_IsPointerLocked: function () {
    return document.pointerLockElement ? 1 : 0;
  }
});
