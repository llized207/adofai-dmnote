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
    /// 프리셋 JSON을 통째로 저장해요. 다만 들어 있는 이미지·폰트·소리(embedded*)는 크기가 커서 빼고 그대로 둬요.
    /// 색을 끌 때처럼 잇달아 바뀌는 것은 0.35초 단위로 한 번으로 묶어요.
    /// </summary>
    public sealed partial class EditorWindow
    {
        readonly List<string> undoStack = new List<string>();
        readonly List<string> redoStack = new List<string>();
        string undoBase;              // 지금 상태 (마지막으로 묶은 뒤)
        object undoRoot;              // 이 스택이 속한 프리셋 객체
        bool undoPending;
        double undoAt;
        const int UndoMax = 80;

        static bool Heavy(string key) { return key.StartsWith("embedded", StringComparison.Ordinal); }

        string Snapshot()
        {
            var root = ov.CurrentPreset.Root;
            var light = new Dictionary<string, object>();
            foreach (var kv in root) if (!Heavy(kv.Key)) light[kv.Key] = kv.Value;
            return Json.Write(light);
        }

        /// <summary>매 프레임: 프리셋이 바뀌었으면 처음부터, 묶을 시간이 지났으면 묶기.</summary>
        void UndoTick()
        {
            var p = ov.CurrentPreset;
            if (p == null) return;
            if (!ReferenceEquals(undoRoot, p.Root))
            {
                undoRoot = p.Root;
                undoStack.Clear(); redoStack.Clear();
                undoBase = Snapshot();
                undoPending = false;
                return;
            }
            if (undoPending && InputHook.Now - undoAt > 0.35 && drag == DragMode.None && cpDrag == 0 && slId == null) CommitUndo();
        }

        void MarkUndo()
        {
            undoPending = true;
            undoAt = InputHook.Now;
        }

        void CommitUndo()
        {
            undoPending = false;
            if (undoBase == null) { undoBase = Snapshot(); return; }
            string now = Snapshot();
            if (now == undoBase) return;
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
            string snap = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            to.Add(undoBase);
            undoBase = snap;
            Restore(snap);
            Toast(redo ? "다시 실행했어요" : "되돌렸어요");
        }

        void Restore(string snap)
        {
            var data = Json.Parse(snap) as Dictionary<string, object>;
            if (data == null) return;
            var p = ov.CurrentPreset;
            var root = p.Root;
            var drop = new List<string>();
            foreach (var k in root.Keys) if (!Heavy(k) && !data.ContainsKey(k)) drop.Add(k);
            foreach (var k in drop) root.Remove(k);
            foreach (var kv in data) root[kv.Key] = kv.Value;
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
        }
    }
}
