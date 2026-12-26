// ADOFAI KeyViewer (얼불춤 UMM 모드) - Copyright (C) 2026 라이즈 llized
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;

namespace DMNoteKeyViewer.Core
{
    /// <summary>
    /// 숫자 칸 밑 슬라이더의 범위와 눈금. 적을 수 있는 범위보다 좁게(자주 쓰는 만큼) 잡고,
    /// 지금 값이 그 밖이면 값이 들어오게 넓혀요. 더 큰 값은 지금처럼 숫자로 적으면 돼요.
    /// </summary>
    public struct SlideRange
    {
        public float Lo, Hi;
        public bool Curve; // 작은 값을 세밀하게 (범위가 아주 넓을 때)

        public SlideRange(float lo, float hi) { Lo = lo; Hi = hi; Curve = lo >= 0 && hi >= 1000; }

        // 숫자 칸 이름 → 슬라이더 범위
        static readonly Dictionary<string, float[]> table = new Dictionary<string, float[]>
        {
            // 위치·크기 (위치는 화면에 있는 요소들에 맞춰 따로 정해요)
            { "size", new float[] { 1, 300 } }, { "msize", new float[] { 1, 300 } }, { "rot", new float[] { -180, 180 } }, { "mrot", new float[] { -180, 180 } }, { "mgap", new float[] { -20, 100 } },
            // 글자·카운터
            { "fs", new float[] { 1, 72 } }, { "cfs", new float[] { 1, 72 } }, { "cgap", new float[] { -20, 50 } }, { "tl", new float[] { 0, 10 } }, { "ctl", new float[] { 0, 10 } },
            { "anscale", new float[] { 50, 300 } }, { "anms", new float[] { 1, 999 } },
            // 테두리·라운딩
            { "pxs", new float[] { 1, 30 } }, { "bw", new float[] { 0, 20 } }, { "br", new float[] { 0, 100 } }, { "crad", new float[] { 0, 100 } }, { "cbw", new float[] { 0, 20 } }, { "irad", new float[] { 0, 200 } }, { "iolw", new float[] { 0, 30 } },
            // 그림자
            { "shpos", new float[] { -50, 50 } }, { "shblur", new float[] { 0, 50 } }, { "cshpos", new float[] { -50, 50 } }, { "ishpos", new float[] { -50, 50 } }, { "ishb", new float[] { 0, 50 } }, { "cshb", new float[] { 0, 50 } },
            { "tspos", new float[] { -20, 20 } }, { "ctspos", new float[] { -20, 20 } }, { "tshp", new float[] { -50, 50 } }, { "tshb", new float[] { 0, 50 } },
            // 누르는 애니메이션·판정·소리
            { "pam", new float[] { -100, 90 } }, { "pams", new float[] { 30, 999 } }, { "judgeop", new float[] { 0, 100 } }, { "vol", new float[] { 0, 100 } },
            // 노트
            { "noff", new float[] { -100, 100 } }, { "nw", new float[] { 1, 200 } }, { "nop", new float[] { 0, 100 } }, { "nbw", new float[] { 0, 20 } }, { "nbr", new float[] { 0, 50 } }, { "gs", new float[] { 0, 50 } }, { "go", new float[] { 0, 100 } },
            { "nimgs", new float[] { 10, 300 } }, { "nimgo", new float[] { 0, 100 } },
            { "ns1", new float[] { 70, 3000 } }, { "ns2", new float[] { 20, 1000 } }, { "ns3", new float[] { 0, 300 } }, { "ns7", new float[] { 0, 300 } }, { "ns4", new float[] { 1, 200 } }, { "ns5", new float[] { 0, 300 } }, { "ns6", new float[] { 0, 3000 } },
            { "on1", new float[] { 70, 3000 } }, { "on2", new float[] { 20, 1000 } }, { "on3", new float[] { 0, 300 } }, { "on7", new float[] { 0, 300 } }, { "on4", new float[] { 1, 200 } }, { "on5", new float[] { 0, 300 } }, { "on6", new float[] { 0, 3000 } },
            // 그래프·노브·커서 트래커
            { "gsp", new float[] { 500, 10000 } }, { "ksens", new float[] { 0, 5 } }, { "csens", new float[] { 0.1f, 5 } }, { "cret", new float[] { 0, 999 } }, { "cdot", new float[] { 1, 60 } }, { "ctms", new float[] { 0, 2000 } }, { "ctw", new float[] { 0, 20 } },
            // 캠·영상
            { "copa", new float[] { 0, 100 } }, { "cl", new float[] { 0, 90 } }, { "cr", new float[] { 0, 90 } }, { "ct", new float[] { 0, 90 } }, { "cb", new float[] { 0, 90 } },
            { "vspd", new float[] { 10, 400 } }, { "vvol", new float[] { 0, 100 } }, { "vbri", new float[] { 0, 200 } }, { "vcon", new float[] { 0, 200 } }, { "vscale", new float[] { 1, 300 } }, { "pmic", new float[] { 10, 400 } }, { "vst", new float[] { 0, 60 } }, { "ven", new float[] { 0, 60 } },
            // 이미지·스프라이트
            { "tms", new float[] { 0, 1000 } }, { "pms", new float[] { 1, 2000 } }, { "ibri", new float[] { 0, 200 } }, { "icon", new float[] { 0, 200 } }, { "isat", new float[] { 0, 200 } }, { "ihue", new float[] { -180, 180 } }, { "iopa", new float[] { 0, 100 } },
            { "move", new float[] { -100, 100 } }, { "turn", new float[] { -180, 180 } }, { "zoom", new float[] { 10, 300 } }, { "imdk", new float[] { 0, 100 } }, { "cp_ang", new float[] { 0, 359 } },
            // 텍스트
            { "tsz", new float[] { 4, 200 } }, { "twt", new float[] { 100, 900 } }, { "tsp", new float[] { -50, 100 } }, { "tlw", new float[] { 0, 30 } },
            // 편집 창
            { "gsnap", new float[] { 0, 50 } }, { "uiscale", new float[] { 50, 150 } }, { "omargin", new float[] { 0, 300 } },
        };

        /// <summary>숫자 칸 이름으로 범위 찾기. 눌림 상태(afs, tla …)처럼 앞뒤에 붙은 글자는 떼고 봐요.</summary>
        public static bool Find(string id, out SlideRange r)
        {
            float[] v; r = new SlideRange(0, 100);
            if (id == null) return false;
            if (!table.TryGetValue(id, out v) && !(id.Length > 1 && table.TryGetValue(id.Substring(0, id.Length - 1), out v)) && !(id[0] == 'a' && table.TryGetValue(id.Substring(1), out v))) return false;
            r = new SlideRange(v[0], v[1]);
            return true;
        }

        /// <summary>값이 범위 밖이면 들어오게 넓혀요 (여유를 두고 깔끔한 수로).</summary>
        public SlideRange Fit(float v)
        {
            var r = this;
            if (float.IsNaN(v) || float.IsInfinity(v)) return r;
            if (v > r.Hi) r.Hi = Nice(v * 1.25f);
            if (v < r.Lo) r.Lo = v < 0 ? -Nice(-v * 1.25f) : 0;
            if (r.Lo < 0) r.Curve = false;
            return r;
        }

        static float Nice(float v)
        {
            float p = (float)Math.Pow(10, Math.Floor(Math.Log10(Math.Max(1, v)))) / 2;
            return (float)Math.Ceiling(v / p) * p;
        }

        /// <summary>한 칸: 범위가 넓을수록 큼직하게. fine(Shift)이면 0.1까지.</summary>
        public float Step(bool fine)
        {
            float w = Hi - Lo;
            if (fine) return w > 1000 ? 1 : 0.1f;
            return w > 5000 ? 50 : w >= 1000 ? 10 : w > 40 ? 1 : w > 5 ? 0.5f : 0.1f;
        }

        /// <summary>값 → 막대 위 자리 0~1.</summary>
        public float T(float v)
        {
            if (!(Hi > Lo) || float.IsNaN(v)) return 0;
            float t = Math.Max(0, Math.Min(1, (v - Lo) / (Hi - Lo)));
            return Curve ? (float)Math.Sqrt(t) : t;
        }

        /// <summary>막대 위 자리 → 값 (눈금에 맞춰서). 끝까지 끌면 딱 끝 값.</summary>
        public float At(float t, bool fine)
        {
            if (t <= 0) return Lo;
            if (t >= 1) return Hi;
            if (Curve) t *= t;
            double st = Step(fine), v = Math.Round((Lo + (Hi - Lo) * t) / st) * st;
            return (float)Math.Round(Math.Max(Lo, Math.Min(Hi, v)), 1);
        }
    }
}
