# 把 ROAD_FILM=1 拍的畫面剪成短影片。用法：python3 game/tools/film.py <素材資料夾> <輸出.mp4>
import sys, os, subprocess, wave
import numpy as np
src, out = sys.argv[1], sys.argv[2]; rate = 44100; fps = 30
# 每一段用素材的第幾格到第幾格（從那一段開頭算起）
CUTS = [('hit', 0, 84), ('walk', 0, 96), ('kids', 6, 76), ('kids', 112, 236), ("gift", 0, 176), ("end", 0, 84)]
start, heard, last = {}, [], None
for l in open(src + '/film.txt'):
    p = l.strip().split('|')
    if p[1] == 'cut': start[p[2]] = int(p[0])
    else: heard.append((int(p[0]), p[1], float(p[2]), float(p[3]), float(p[4])))
frames, clips = [], {}
total = sum(b - a for _, a, b in CUTS); mix = np.zeros((total * rate // fps, 2), np.float32); at = 0
for name, a, b in CUTS:
    s = start[name]; frames += [os.path.abspath(f'{src}/f{i:05d}.jpg') for i in range(s + a, s + b)]; end = (at + b - a) * rate // fps
    for f, k, vol, pan, wait in heard:
        if not s + a <= f < s + b: continue
        if k not in clips: clips[k] = np.fromfile(f'{src}/{k}.raw', np.float32).reshape(-1, 2)
        i = int(((at + f - s - a) / fps + wait) * rate); c = clips[k][:max(0, end - i)].copy()
        if not len(c): continue
        n = min(len(c), rate // 5)
        if i + len(c) >= end: c[-n:] *= np.linspace(1, 0, n)[:, None]
        c[:, 0] *= vol * min(1, 1 - pan); c[:, 1] *= vol * min(1, 1 + pan); mix[i:i + len(c)] += c
    at += b - a
mix = np.tanh(mix * .9); print(f'{total / fps:.1f} 秒，聲音最大 {np.abs(mix).max():.2f}，平均 {np.sqrt((mix ** 2).mean()):.3f}')
missing = [f for f in frames if not os.path.exists(f)]; assert not missing, missing[:3]
w = wave.open(src + '/mix.wav', 'wb'); w.setnchannels(2); w.setsampwidth(2); w.setframerate(rate); w.writeframes((mix * 32000).astype(np.int16).tobytes()); w.close()
open(src + '/frames.txt', 'w').write('\n'.join(frames))
if os.path.exists(out): os.remove(out)
subprocess.check_call(['swift', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'film.swift'), src + '/frames.txt', src + '/mix.wav', out, str(fps)])
