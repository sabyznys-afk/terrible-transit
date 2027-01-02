# watch.sh fps files: contact sheets, loudness, black and frozen stretches
f=$1; shift
for v in "$@"; do ( b=$(basename $v .mp4); ffmpeg -v error -y -i $v -vf "fps=$f,scale=216:-1,tile=10x8" -frames:v 1 -q:v 3 out/w_$b.jpg; echo "$b $(ffmpeg -hide_banner -i $v -vf blackdetect=d=0.1,freezedetect=n=0.001:d=0.5 -af ebur128=peak=true,silencedetect=n=-45dB:d=0.4 -f null - 2>&1 | grep -E '^ +(I|LRA|Peak):|black_start|freeze_start|silence_start' | tail -12 | tr -s ' \n' ' ')" ) & done; wait
