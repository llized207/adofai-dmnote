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

    /// <summary>방향 (단위 사원수). 화면 기준 축으로 이어서 돌려도 걸리거나 뒤집히는 각도가 없어요.</summary>
    public struct Spin
    {
        public double W, X, Y, Z;
        public static readonly Spin None = new Spin { W = 1 };

        /// <summary>좌우로 yaw도, 그다음 위아래로 pitch도.</summary>
        public static Spin Of(float yaw, float pitch)
        {
            double a = yaw * Math.PI / 360, b = pitch * Math.PI / 360;
            return new Spin { W = Math.Cos(b), X = Math.Sin(b) } * new Spin { W = Math.Cos(a), Y = Math.Sin(a) };
        }

        public static Spin operator *(Spin a, Spin b)
        {
            return new Spin
            {
                W = a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z, X = a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
                Y = a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X, Z = a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
            }.Unit();
        }

        Spin Unit()
        {
            double n = Math.Sqrt(W * W + X * X + Y * Y + Z * Z);
            return n < 1e-9 ? None : new Spin { W = W / n, X = X / n, Y = Y / n, Z = Z / n };
        }

        /// <summary>a에서 b로 t만큼 (짧은 쪽으로).</summary>
        public static Spin Between(Spin a, Spin b, double t)
        {
            double dot = a.W * b.W + a.X * b.X + a.Y * b.Y + a.Z * b.Z, s = dot < 0 ? -1 : 1, u = 1 - t, v = t;
            dot = Math.Min(1, Math.Abs(dot));
            if (dot < 0.9995) { double h = Math.Acos(dot), q = Math.Sin(h); u = Math.Sin(u * h) / q; v = Math.Sin(v * h) / q; }
            v *= s;
            return new Spin { W = a.W * u + b.W * v, X = a.X * u + b.X * v, Y = a.Y * u + b.Y * v, Z = a.Z * u + b.Z * v }.Unit();
        }
    }

    /// <summary>
    /// 편집 창 3D 보기의 계산: 키뷰어 좌표의 층들을 가운데(Cx, Cy) 기준으로 돌려서 화면에 (원근 없이).
    /// 안 돌리고 깊이가 0이면 2D 화면과 똑같아요.
    /// </summary>
    public sealed class Stack3D
    {
        public Spin Dir = Spin.None;
        public float Cx, Cy;             // 가운데 (키뷰어 좌표)
        public float Sx, Sy, Zoom = 1;   // 가운데가 놓일 화면 자리, 키뷰어 1px의 화면 크기

        /// <summary>뒤에서 보는 중: 위층이 멀리 있어서 그리는 순서를 뒤집어야 해요.</summary>
        public bool Behind { get { return 1 - 2 * (Dir.X * Dir.X + Dir.Y * Dir.Y) < 0; } }

        /// <summary>키뷰어 좌표 → 화면. depth: 앞으로 나온 정도, shift: 옆으로 비킨 정도 (둘 다 키뷰어 px).</summary>
        public Plane2 Layer(float depth, float shift)
        {
            double w = Dir.W, x = Dir.X, y = Dir.Y, z = Dir.Z;
            var m = new Plane2
            {
                A = Zoom * (float)(1 - 2 * (y * y + z * z)), B = Zoom * (float)(2 * (x * y - w * z)),
                C = Zoom * (float)(2 * (x * y + w * z)), D = Zoom * (float)(1 - 2 * (x * x + z * z)),
            };
            float x0 = shift - Cx;
            m.E = Sx + m.A * x0 - m.B * Cy + Zoom * depth * (float)(2 * (x * z + w * y));
            m.F = Sy + m.C * x0 - m.D * Cy + Zoom * depth * (float)(2 * (y * z - w * x));
            return m;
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
