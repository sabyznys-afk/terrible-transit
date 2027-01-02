"""take the ElevenLabs effects from Downloads, trim silence at both ends, save as assets/el/<name>.wav; lists what is missing"""
import glob,os,subprocess
from concurrent.futures import ThreadPoolExecutor
D=os.path.expanduser("~/Downloads/"); O="C:/tt-studio/assets/el/"
N=dict(crash="Heavy_city_bus",tire_screech="Large_city_bus",thud="A_heavy_person",engine_city="Interior_of_an",engine_loop="Old_bus_engine",luggage_thump="Several_suitcase",crickets="Awkward_silence",scream="A_small_crowd",heart="Slow_tense",boom="Deep_cinematic",tick="Fast_ticking",cash_ding="Cheerful_video",pop="Short_soft_bubble",record_scratch="Vinyl_record",sting="Short_dramatic",whoosh="Fast_heavy",bus_horn="Loud_old",stars="Video_game_level",sad_trombone="Sad_trombone",zap="Two_way_radio",stop_chime="City_bus_stop",stamp="Heavy_rubber",freeze_frame_shutter="Press_photog",drone="Dark_low")
def one(k):
    f=sorted(glob.glob(D+N[k]+"*.wav"),key=os.path.getmtime)
    if not f: return k
    t="silenceremove=start_periods=1:start_threshold=-42dB,areverse,silenceremove=start_periods=1:start_threshold=-50dB,areverse"
    subprocess.run(["ffmpeg","-v","error","-y","-i",f[-1],"-af",("atrim=start=2.1,asetpts=PTS-STARTPTS," if k=="engine_loop" else "")+t,"-ac","1","-ar","48000",O+k+".wav"],check=True)
with ThreadPoolExecutor(6) as e: m=[x for x in e.map(one,N) if x]
print(len(N)-len(m),"in place; missing:",m)
