// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// 이 파일에는 DM Note (Copyright (C) 2024 DM NOTE, GPL-3.0-only,
// https://github.com/DmNote-App/DmNote, 커밋 d4c8a32 2026-12-17)의 코드·규칙을
// C#으로 옮기고 고친 부분이 있어요. 수정: 2026-12-19 ~ 2026-12-20, 라이즈 llized. 자세한 건 NOTICE.md
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DMNoteKeyViewer.Core;
using UnityEngine;

namespace DMNoteKeyViewer
{
    /// <summary>
    /// 되돌리기 (Ctrl+Z) / 다시 실행 (Ctrl+Y, Ctrl+Shift+Z).
    /// 프리셋 상태를 조각으로 나눠 저장해요 (UndoState). 들어 있는 이미지·폰트·소리(embedded*)는 크기가 커서 빼고 그대로 둬요.
    /// 색을 끌 때처럼 잇달아 바뀌는 것은 0.35초 단위로 한 번으로 묶어요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        readonly List<UndoState> undoStack = new List<UndoState>();
        readonly List<UndoState> redoStack = new List<UndoState>();
        UndoState undoBase;              // 지금 상태 (마지막으로 묶은 뒤)
        object undoRoot;              // 이 스택이 속한 프리셋 객체
        bool undoPending;
        UndoState.Maker undoMaker;
        double undoAt;
        const int UndoMax = 80;

        UndoState Snapshot() { return UndoState.Take(ov.CurrentPreset.Root, undoBase); }

        /// <summary>매 프레임: 프리셋이 바뀌었으면 처음부터, 묶을 시간이 지났으면 묶기.</summary>
        void UndoTick()
        {
            var p = ov.CurrentPreset;
            if (p == null) return;
            if (!ReferenceEquals(undoRoot, p.Root))
            {
                undoRoot = p.Root;
                undoStack.Clear(); redoStack.Clear();
                undoBase = null; undoBase = Snapshot();
                undoPending = false; undoMaker = null;
                return;
            }
            if (undoPending && InputHook.Now - undoAt > 0.35 && drag == DragMode.None && cpDrag == 0 && slId == null && Event.current.type == EventType.Repaint)
            {
                // 프레임마다 조금씩 담아요
                if (undoMaker == null) undoMaker = new UndoState.Maker(p.Root, undoBase);
                if (undoMaker.Step(1)) CommitUndo();
            }
        }

        void MarkUndo()
        {
            undoPending = true; undoMaker = null;
            undoAt = InputHook.Now;
        }

        void CommitUndo()
        {
            undoPending = false;
            if (undoBase == null) { undoBase = Snapshot(); return; }
            var now = undoMaker != null && undoMaker.Done != null ? undoMaker.Done : Snapshot(); undoMaker = null;
            if (ReferenceEquals(now, undoBase)) return;
            undoStack.Add(undoBase);
            if (undoStack.Count > UndoMax) undoStack.RemoveAt(0);
            redoStack.Clear();
            undoBase = now;
        }

        void Undo(bool redo)
        {
            CommitEditIfAny();
            if (undoPending) CommitUndo();
            var from = redo ? redoStack : undoStack;
            var to = redo ? undoStack : redoStack;
            if (from.Count == 0) { Toast(redo ? "다시 실행할 것이 없어요" : "되돌릴 것이 없어요"); return; }
            var snap = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            to.Add(undoBase);
            undoBase = snap;
            Restore(snap);
            Toast(redo ? "다시 실행했어요" : "되돌렸어요");
        }

        void Restore(UndoState snap)
        {
            var p = ov.CurrentPreset;
            var root = p.Root;
            snap.Restore(root);
            bool fresh = Sc != null && Sc.Relink();
            p.Notes = NoteSettings.Parse(J.Obj(root, "noteSettings"));
            SlideStop();
            CancelCapture();
            CloseSub();
            fontPage = false;
            selKind = -1;
            sel.Clear();
            SnapHosts();
            FontLib.Invalidate();
            ov.HasUnsavedEdits = true;
            ov.EditRebake();
            if (fresh) ov.HurryRebake();
        }
    }
}
