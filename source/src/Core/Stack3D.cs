// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>평면 변환: x' = A·x + B·y + E,  y' = C·x + D·y + F.</summary>
    public struct Plane2
    {
        public float A, B, C, D, E, F;
        public void Apply(float x, float y, out float ox, out float oy) { ox = A * x + B * y + E; oy = C * x + D * y + F; }
        public bool Invert(float x, float y, out float ox, out float oy)
        {
            float det = A * D - B * C;
            if (Math.Abs(det) < 1e-9f) { ox = oy = 0; return false; }
            x -= E; y -= F;
            ox = (D * x - B * y) / det; oy = (A * y - C * x) / det;
            return true;
        }
    }

    /// <summary>
    /// 편집 창 3D 보기의 계산: 키뷰어 좌표의 층들을 가운데(Cx, Cy) 기준으로 돌려서 화면에 (원근 없이).
    /// 각도와 깊이가 0이면 2D 화면과 똑같아요. 앞쪽(깊이가 큰 쪽)은 늘 보는 사람 쪽이에요.
    /// </summary>
    public sealed class Stack3D
    {
        public const float MaxAngle = 80;
        public float Yaw, Pitch;         // 도
        public float Cx, Cy;             // 가운데 (키뷰어 좌표)
        public float Sx, Sy, Zoom = 1;   // 가운데가 놓일 화면 자리, 키뷰어 1px의 화면 크기

        /// <summary>키뷰어 좌표 → 화면. depth: 앞으로 나온 정도, shift: 옆으로 비킨 정도 (둘 다 키뷰어 px).</summary>
        public Plane2 Layer(float depth, float shift)
        {
            double y = Yaw * Math.PI / 180, p = Pitch * Math.PI / 180;
            float cy = (float)Math.Cos(y), sy = (float)Math.Sin(y), cp = (float)Math.Cos(p), sp = (float)Math.Sin(p);
            var m = new Plane2 { A = Zoom * cy, B = 0, C = Zoom * sy * sp, D = Zoom * cp };
            float x0 = shift - Cx;
            m.E = Sx + m.A * x0 + Zoom * depth * sy;
            m.F = Sy + m.C * x0 - m.D * Cy - Zoom * depth * cy * sp;
            return m;
        }

        public void Turn(float dx, float dy)
        {
            Yaw = Math.Max(-MaxAngle, Math.Min(MaxAngle, Yaw + dx));
            Pitch = Math.Max(-MaxAngle, Math.Min(MaxAngle, Pitch + dy));
        }

        /// <summary>
        /// 순서 바꾸기 (목록은 맨 위가 0번). up/down은 바로 옆의 보이는 것과 자리를 바꾸고, top/bottom은 끝으로.
        /// 바뀐 게 없으면 false.
        /// </summary>
        public static bool Move<T>(List<T> list, int i, string how, Func<T, bool> hidden)
        {
            if (i < 0 || i >= list.Count) return false;
            int j;
            if (how == "top") j = 0;
            else if (how == "bottom") j = list.Count - 1;
            else
            {
                int d = how == "up" ? -1 : 1;
                j = i + d;
                while (j >= 0 && j < list.Count && hidden(list[j])) j += d;
                if (j < 0 || j >= list.Count) return false;
                var t = list[i]; list[i] = list[j]; list[j] = t; // 사이의 숨긴 것들은 제자리
                return true;
            }
            if (i == j) return false;
            var x = list[i]; list.RemoveAt(i); list.Insert(j, x);
            return true;
        }
    }
}
