"""Build a local listening page for a folder of sound takes, so the user can hear and pick before anything is wired.

usage: python listen_page.py <folder> [--title "Sounds"] [--note "what to listen for"]
  Groups files by name without the trailing take number (hit_1.ogg, hit_2.ogg -> group "hit").
  Each take gets a play button and a pick radio; "Repeat x6" plays a take 6 times 0.35 s apart (to hear
  how it feels when spammed in game); the picks show as one line to copy back into the chat.
  If measure_takes.py was run first, each take shows its numbers (length, start delay, peak, brightness) and
  its flags in red, so the user knows what to listen for.
Writes <folder>/index.html; open it in a browser (files load from the same folder, no server needed).
"""
import argparse
import html
import json
import os
import re
import sys

EXT = (".ogg", ".wav", ".mp3", ".flac", ".opus", ".m4a")

PAGE = """<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>{title}</title>
<style>
:root{{--bg:#f6f1ea;--card:#fff;--ink:#2a2230;--mute:#7a6f80;--line:#e5dccf;--a:#e8742c;--sel:#2f9e5b}}
@media (prefers-color-scheme:dark){{:root{{--bg:#1b1820;--card:#26222c;--ink:#eee8f2;--mute:#a59cab;--line:#3a3442}}}}
*{{box-sizing:border-box}} body{{margin:0;background:var(--bg);color:var(--ink);font:15px/1.5 system-ui,Segoe UI,sans-serif}}
main{{max-width:1000px;margin:0 auto;padding:20px 16px 60px}} h1{{font-size:22px;margin:0 0 4px}}
.sub{{color:var(--mute);margin:0 0 14px}} .ctl{{display:flex;gap:16px;flex-wrap:wrap;align-items:center;color:var(--mute);font-size:13px;margin-bottom:14px}}
.card{{background:var(--card);border:1px solid var(--line);border-radius:14px;padding:14px;margin-bottom:12px}}
h2{{font-size:16px;margin:0 0 8px}} .takes{{display:flex;flex-wrap:wrap;gap:8px}}
.take{{display:flex;align-items:center;gap:6px;border:1px solid var(--line);border-radius:10px;padding:6px 8px}}
.take.on{{border-color:var(--sel);box-shadow:0 0 0 2px var(--sel) inset}}
button{{font:inherit;border:0;border-radius:8px;padding:6px 12px;cursor:pointer;color:#fff;background:var(--a);font-weight:600}}
button.ghost{{background:transparent;color:var(--mute);border:1px solid var(--line);font-weight:500;padding:4px 8px;font-size:12px}}
.dur{{color:var(--mute);font-size:12px;font-variant-numeric:tabular-nums}} .flag{{color:#c8402f;font-size:12px;font-weight:600}}
.take{{flex-wrap:wrap}} .meas{{flex-basis:100%;font-size:12px;color:var(--mute)}}
#picks{{width:100%;font:13px ui-monospace,Consolas,monospace;padding:8px;border-radius:8px;border:1px solid var(--line);background:var(--card);color:var(--ink)}}
</style></head><body><main>
<h1>{title}</h1><p class="sub">{note}</p>
<div class="ctl"><label>Volume <input id="vol" type="range" min="0" max="1" step="0.05" value="0.8"></label>
<span>Picks to copy back:</span></div>
<textarea id="picks" rows="2" readonly></textarea>
<div id="groups"></div>
</main><script>
const G={groups};const M={measure};
const picks={{}};const vol=document.getElementById('vol');
function play(f){{const a=new Audio(encodeURI(f));a.volume=+vol.value;a.play();return a;}}
function rep(f){{for(let i=0;i<6;i++)setTimeout(()=>play(f),i*350);}}
function show(){{document.getElementById('picks').value=Object.entries(picks).map(([g,f])=>g+' = '+f).join('; ');
  document.querySelectorAll('.take').forEach(t=>t.classList.toggle('on',picks[t.dataset.g]===t.dataset.f));}}
const root=document.getElementById('groups');
for(const [g,files] of Object.entries(G)){{const c=document.createElement('section');c.className='card';
  c.innerHTML='<h2></h2><div class="takes"></div>';c.querySelector('h2').textContent=g+' ('+files.length+')';
  const box=c.querySelector('.takes');
  for(const f of files){{const t=document.createElement('div');t.className='take';t.dataset.g=g;t.dataset.f=f;
    const b=document.createElement('button');b.textContent=f.replace(/\\.[^.]+$/,'');b.onclick=()=>play(f);
    const r=document.createElement('button');r.className='ghost';r.textContent='Repeat x6';r.onclick=()=>rep(f);
    const p=document.createElement('button');p.className='ghost';p.textContent='Pick';p.onclick=()=>{{picks[g]=f;show();}};
    const d=document.createElement('span');d.className='dur';
    const a=new Audio(encodeURI(f));a.preload='metadata';a.onloadedmetadata=()=>d.textContent=a.duration.toFixed(2)+' s';
    t.append(b,d,r,p);
    const m=M[f];if(m){{const x=document.createElement('div');x.className='meas';
      if(m.length!==undefined)x.textContent=m.length.toFixed(2)+' s, starts '+m.onset_ms+' ms, peak '+m.peak_db+' dB, '+m.brightness_hz+' Hz ';
      if(m.flags&&m.flags.length){{const fl=document.createElement('span');fl.className='flag';fl.textContent=m.flags.join(' | ');x.append(fl);}}
      t.append(x);}}
    box.append(t);}}
  root.append(c);}}
show();
</script></body></html>
"""


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("folder"); ap.add_argument("--title", default="Sounds"); ap.add_argument("--note", default="")
    a = ap.parse_args()
    files = sorted(f for f in os.listdir(a.folder) if f.lower().endswith(EXT))
    if not files:
        sys.exit("no audio files in " + a.folder)
    groups = {}
    for f in files:
        g = re.sub(r"[_-]?(take)?\d+$", "", os.path.splitext(f)[0]) or os.path.splitext(f)[0]
        groups.setdefault(g, []).append(f)
    mpath = os.path.join(a.folder, "measure.json")
    measure = json.load(open(mpath, encoding="utf-8")) if os.path.exists(mpath) else {}
    page = PAGE.format(title=html.escape(a.title), note=html.escape(a.note), groups=json.dumps(groups),
                       measure=json.dumps(measure))
    out = os.path.join(a.folder, "index.html")
    with open(out, "w", encoding="utf-8") as fh:
        fh.write(page)
    print(f"{len(files)} takes in {len(groups)} groups -> {out}")


if __name__ == "__main__":
    main()
