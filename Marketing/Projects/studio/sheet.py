import sys,glob
from PIL import Image,ImageDraw
out,cols,w=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]); fs=[f for a in sys.argv[4:] for f in sorted(glob.glob(a))]
h=w*16//9; rows=-(-len(fs)//cols); S=Image.new("RGB",(cols*w,rows*h))
for i,f in enumerate(fs):
    im=Image.open(f).resize((w,h)); ImageDraw.Draw(im).text((4,4),f.replace("\\","/").split("/")[-1][:-4],fill="red"); S.paste(im,(i%cols*w,i//cols*h))
S.save(out,quality=85)
