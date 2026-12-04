const fs=require('fs'),zlib=require('zlib');
function read(path){
 const b=fs.readFileSync(path);let at=8,width,height,all=[];
 while(at<b.length){const len=b.readUInt32BE(at),type=b.toString('ascii',at+4,at+8),d=b.subarray(at+8,at+8+len);if(type==='IHDR'){width=d.readUInt32BE(0);height=d.readUInt32BE(4);if(d[8]!==8||d[9]!==6)throw Error('Need RGBA8 PNG');}if(type==='IDAT')all.push(d);at+=len+12;}
 const src=zlib.inflateSync(Buffer.concat(all)),stride=width*4,out=Buffer.alloc(stride*height);
 const paeth=(a,b,c)=>{const p=a+b-c,aa=Math.abs(p-a),bb=Math.abs(p-b),cc=Math.abs(p-c);return aa<=bb&&aa<=cc?a:bb<=cc?b:c;};
 for(let y=0;y<height;y++){const f=src[y*(stride+1)];for(let x=0;x<stride;x++){const v=src[y*(stride+1)+1+x],a=x>=4?out[y*stride+x-4]:0,b=y?out[(y-1)*stride+x]:0,c=y&&x>=4?out[(y-1)*stride+x-4]:0;out[y*stride+x]=(v+(f===0?0:f===1?a:f===2?b:f===3?Math.floor((a+b)/2):paeth(a,b,c)))&255;}}
 return{width,height,data:out};
}
let crcTable;function crc(data){if(!crcTable){crcTable=Uint32Array.from({length:256},(_,n)=>{for(let i=0;i<8;i++)n=n&1?0xedb88320^(n>>>1):n>>>1;return n>>>0;});}let c=0xffffffff;for(const x of data)c=crcTable[(c^x)&255]^(c>>>8);return(c^0xffffffff)>>>0;}
function write(path,width,height,data){const chunk=(name,d)=>{const n=Buffer.from(name),out=Buffer.alloc(d.length+12);out.writeUInt32BE(d.length);n.copy(out,4);d.copy(out,8);out.writeUInt32BE(crc(Buffer.concat([n,d])),d.length+8);return out;};const ih=Buffer.alloc(13);ih.writeUInt32BE(width);ih.writeUInt32BE(height,4);ih[8]=8;ih[9]=6;const rows=Buffer.alloc(height*(width*4+1));for(let y=0;y<height;y++)Buffer.from(data.buffer,data.byteOffset+y*width*4,width*4).copy(rows,y*(width*4+1)+1);fs.writeFileSync(path,Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]),chunk('IHDR',ih),chunk('IDAT',zlib.deflateSync(rows)),chunk('IEND',Buffer.alloc(0))]));}
module.exports={read,write};