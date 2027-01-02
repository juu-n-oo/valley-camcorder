"""Resample public elevation and cover for Gyejoksanseong.

Take the same two source rasters as block_geodata.py. No download, login
or geodata reader needed in the game. Local X is east, Z is north.
"""
import gzip
import math
from pathlib import Path
import sys
import os
import numpy as np
from scipy.ndimage import map_coordinates, gaussian_filter, distance_transform_edt, label
import block_geodata

LON,LAT=127.45416,36.39396
def geographic(x,z):
    return LON+x/89675,LAT+z/110980

def bake(inputs,stage):
    here=os.getcwd()
    # The raster reader uses the coordinate system of the active map.
    original=block_geodata.degrees
    try:
        os.chdir(inputs)
        block_geodata.degrees=geographic
        lc=block_geodata.cover()
        def crop(count,step):
            u=np.arange(-count,count+1)*step
            return lc(u[:,None],u[None,:]).copy()
        land=crop(1024,8)
        far=crop(448,32)
        srtm=np.frombuffer(gzip.decompress(Path('N36E127.hgt.gz').read_bytes()),'>i2').reshape((3601,3601)).astype('f')
    finally:
        block_geodata.degrees=original
        os.chdir(here)
    if (srtm<-200).any():
        near=distance_transform_edt(srtm<-200,return_distances=False,return_indices=True)
        srtm=srtm[tuple(near)]
    # SRTM posts are centred on the actual coordinates. Keep peaks and
    # saddles. Single spikes in urban areas don't need to make plateaux.
    def elev(x,z):
        lon,lat=geographic(x,z)
        coords=np.broadcast_arrays((37-lat)*3600,(lon-127)*3600)
        assert all(q.min()>1 and q.max()<3599 for q in coords)
        return map_coordinates(srtm,coords,order=1)
    metres=np.arange(-1152,1153)*30
    level=np.empty((len(metres),len(metres)),'f')
    for i in range(0,len(metres),128):
        x,z=metres[i:i+128,None],metres[None,:]
        fit=34000/np.maximum(34000,np.hypot(x,z))
        level[i:i+128]=elev(x*fit,z*fit)
    # Preserve the branches of the reservoir. Flatten only the connected
    # lake, at the median sampled level over deep water. Rivers below the
    # dam and small isolated ponds keep their separate levels.
    water=far==80
    groups,count=label(water)
    x,z=np.where(water)
    u,v=(x-448)*32,(z-448)*32
    labels=np.bincount(groups[x[(u>1450)&(v>0)],z[(u>1450)&(v>0)]])
    body=groups==np.argmax(labels)
    ix,iz=np.where(distance_transform_edt(body)>1.25)
    lake=float(np.median(elev((ix-448)*32,(iz-448)*32)))
    assert 35<lake<100
    print('RESERVOIR',lake,'ha',round(np.sum(body)*.1024),'patches',count,flush=True)
    ref=np.arange(-448,449)*30/32+448
    density=map_coordinates(gaussian_filter(body.astype('f'),.55),np.broadcast_arrays(ref[:,None],ref[None,:]),order=1)
    patch=level[704:1601,704:1601]
    alpha=np.clip((density-.08)*2,0,1)
    patch+=alpha*(lake-patch)
    # Preserve the relation between the two summits. Sampled tree-tops
    # and the exact modern ground elevation need not coincide.
    grid=np.arange(-480,481,2)
    near=map_coordinates(srtm,np.broadcast_arrays(
        (37-LAT-grid[None,:]/110980)*3600,
        (LON-127+grid[:,None]/89675)*3600),order=3)
    print('LOCAL',near.shape,'central extent',np.min(near[200:290,155:365]),np.max(near[200:290,155:365]))
    print('PANORAMA',level.min(),level.max(),np.unique(land,return_counts=True),flush=True)
    np.savez_compressed(stage/'ridge.npz',near=np.rint(near*10).astype('<i2'),
        height=np.rint(level*10).astype('<i2'),cover=land,belt=far,lake=lake)

if __name__=='__main__':
    bake(Path(sys.argv[1]).resolve(),Path(sys.argv[2]).resolve())
