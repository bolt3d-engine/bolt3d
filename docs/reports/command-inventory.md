# Command inventory of the bundled Blitz3D programs

Blitz3D commit `6beb288cb5962393684a59a4a44ac11524894939`. 325 programs analysed, 3 not analysed. Include-only files count as part of the programs that include them.

## Totals

- Distinct commands used anywhere: 347
- Distinct commands used by `samples/mak` programs: 196
- Commands in the runtime table: 536

## `samples/mak` programs (21), fewest distinct commands first

| Program | Distinct commands |
|---|---:|
| _release/samples/mak/multicam/multicam.bb | 25 |
| _release/samples/mak/teapot/teapot.bb | 37 |
| _release/samples/mak/detailtex/detailtex.bb | 42 |
| _release/samples/mak/fakelight/fakelight.bb | 42 |
| _release/samples/mak/anim/anim.bb | 44 |
| _release/samples/mak/lights/lights.bb | 44 |
| _release/samples/mak/insaner/insaner.bb | 45 |
| _release/samples/mak/createanim/createanim.bb | 47 |
| _release/samples/mak/dragon/dragon.bb | 48 |
| _release/samples/mak/flag/flag.bb | 49 |
| _release/samples/mak/multi_tex/multi_tex.bb | 49 |
| _release/samples/mak/primitives/primitives.bb | 50 |
| _release/samples/mak/pick/pick.bb | 53 |
| _release/samples/mak/tex_render/tex_render.bb | 57 |
| _release/samples/mak/collide/collide.bb | 58 |
| _release/samples/mak/firepaint3d/firepaint3d.bb | 59 |
| _release/samples/mak/driver/driver.bb | 63 |
| _release/samples/mak/insectoids/insectoids.bb | 66 |
| _release/samples/mak/tron/tron.bb | 71 |
| _release/samples/mak/xfighter/xfighter.bb | 85 |
| _release/samples/mak/castle/castle.bb | 108 |

## All commands used

Sorted by programs in `samples/mak`, then programs overall, then name.

| Command | Programs | Mak programs |
|---|---:|---:|
| end | 295 | 21 |
| graphics3d | 291 | 21 |
| flip | 289 | 21 |
| createcamera | 280 | 21 |
| renderworld | 280 | 21 |
| backbuffer | 269 | 21 |
| setbuffer | 268 | 21 |
| text | 148 | 21 |
| keyhit | 95 | 21 |
| updateworld | 85 | 21 |
| color | 50 | 21 |
| endgraphics | 44 | 20 |
| gfxmodedepth | 41 | 20 |
| gfxmodeheight | 41 | 20 |
| gfxmodewidth | 41 | 20 |
| windowed3d | 39 | 20 |
| cls | 35 | 20 |
| apptitle | 34 | 20 |
| countgfxmodes3d | 32 | 20 |
| loadimage | 32 | 20 |
| loadfont | 31 | 20 |
| runtimeerror | 30 | 20 |
| setfont | 30 | 20 |
| graphics | 28 | 20 |
| freeimage | 26 | 20 |
| midhandle | 26 | 20 |
| flushkeys | 25 | 20 |
| fontheight | 25 | 20 |
| stringwidth | 25 | 20 |
| drawblock | 23 | 20 |
| freefont | 21 | 20 |
| positionentity | 259 | 19 |
| turnentity | 134 | 19 |
| createlight | 255 | 17 |
| keydown | 255 | 17 |
| entitytexture | 109 | 15 |
| moveentity | 102 | 14 |
| scaleentity | 57 | 11 |
| createsphere | 54 | 11 |
| scaletexture | 36 | 11 |
| rotateentity | 120 | 10 |
| loadtexture | 103 | 10 |
| createpivot | 42 | 9 |
| entityfx | 31 | 9 |
| createcube | 66 | 8 |
| entityalpha | 38 | 8 |
| copyentity | 35 | 8 |
| translateentity | 19 | 8 |
| rect | 14 | 8 |
| freeentity | 44 | 7 |
| createtexture | 17 | 7 |
| texturebuffer | 15 | 7 |
| rnd | 42 | 6 |
| ambientlight | 36 | 6 |
| millisecs | 35 | 6 |
| entitycolor | 38 | 5 |
| scalemesh | 24 | 5 |
| sin | 24 | 5 |
| flipmesh | 20 | 5 |
| cameraclscolor | 19 | 5 |
| entityradius | 19 | 5 |
| wireframe | 16 | 5 |
| entityshininess | 13 | 5 |
| createplane | 50 | 4 |
| entityz | 41 | 4 |
| entityx | 39 | 4 |
| entityy | 39 | 4 |
| loadmesh | 32 | 4 |
| pointentity | 30 | 4 |
| hideentity | 25 | 4 |
| collisions | 21 | 4 |
| entitytype | 21 | 4 |
| terraindetail | 15 | 4 |
| entityblend | 14 | 4 |
| loadterrain | 14 | 4 |
| animate | 8 | 4 |
| addtriangle | 22 | 3 |
| addvertex | 21 | 3 |
| createmesh | 21 | 3 |
| createsurface | 21 | 3 |
| lightcolor | 19 | 3 |
| cameraviewport | 18 | 3 |
| entityparent | 17 | 3 |
| textureblend | 12 | 3 |
| fitmesh | 10 | 3 |
| resetentity | 8 | 3 |
| createcone | 108 | 2 |
| camerarange | 33 | 2 |
| input | 27 | 2 |
| loadsprite | 20 | 2 |
| cos | 18 | 2 |
| createbrush | 14 | 2 |
| entityorder | 12 | 2 |
| updatenormals | 12 | 2 |
| showentity | 11 | 2 |
| terrainy | 11 | 2 |
| vertexcoords | 11 | 2 |
| lightrange | 10 | 2 |
| captureworld | 9 | 2 |
| entitycollided | 9 | 2 |
| loadbrush | 9 | 2 |
| createmirror | 8 | 2 |
| loadanimmesh | 7 | 2 |
| terrainshading | 7 | 2 |
| createcylinder | 6 | 2 |
| hwmultitex | 5 | 2 |
| addanimseq | 4 | 2 |
| copyrect | 4 | 2 |
| setanimkey | 4 | 2 |
| terrainsize | 4 | 2 |
| aligntovector | 2 | 2 |
| animlength | 2 | 2 |
| animseq | 2 | 2 |
| animtime | 2 | 2 |
| left | 20 | 1 |
| lower | 20 | 1 |
| mousex | 20 | 1 |
| mousey | 20 | 1 |
| entitypickmode | 19 | 1 |
| scalesprite | 19 | 1 |
| camerapick | 18 | 1 |
| camerafogmode | 17 | 1 |
| camerafogrange | 17 | 1 |
| vertexx | 15 | 1 |
| vertexy | 15 | 1 |
| camerazoom | 13 | 1 |
| countvertices | 13 | 1 |
| graphicsheight | 13 | 1 |
| graphicswidth | 13 | 1 |
| camerafogcolor | 12 | 1 |
| entityyaw | 12 | 1 |
| mousedown | 12 | 1 |
| loadmd2 | 11 | 1 |
| movemouse | 11 | 1 |
| loadsound | 10 | 1 |
| rotatesprite | 10 | 1 |
| rand | 9 | 1 |
| animatemd2 | 8 | 1 |
| brushtexture | 8 | 1 |
| drawimage | 8 | 1 |
| entitypitch | 8 | 1 |
| mousexspeed | 8 | 1 |
| mouseyspeed | 8 | 1 |
| playsound | 8 | 1 |
| entityroll | 7 | 1 |
| spriteviewmode | 7 | 1 |
| clscolor | 6 | 1 |
| createlistener | 6 | 1 |
| emitsound | 6 | 1 |
| tformedx | 6 | 1 |
| tformedz | 6 | 1 |
| brushcolor | 5 | 1 |
| freebrush | 5 | 1 |
| lightconeangles | 5 | 1 |
| load3dsound | 5 | 1 |
| collisionentity | 4 | 1 |
| countcollisions | 4 | 1 |
| entitydistance | 4 | 1 |
| joydown | 4 | 1 |
| joyxdir | 4 | 1 |
| joyydir | 4 | 1 |
| modifyterrain | 4 | 1 |
| positiontexture | 4 | 1 |
| tformpoint | 4 | 1 |
| cameraclsmode | 3 | 1 |
| changedir | 3 | 1 |
| collisiony | 3 | 1 |
| createimage | 3 | 1 |
| handlesprite | 3 | 1 |
| imagebuffer | 3 | 1 |
| imageheight | 3 | 1 |
| lightmesh | 3 | 1 |
| paintentity | 3 | 1 |
| resizeimage | 3 | 1 |
| terrainheight | 3 | 1 |
| tileblock | 3 | 1 |
| collisionny | 2 | 1 |
| collisionx | 2 | 1 |
| collisionz | 2 | 1 |
| entityautofade | 2 | 1 |
| getentitytype | 2 | 1 |
| loadanimimage | 2 | 1 |
| paintsurface | 2 | 1 |
| soundvolume | 2 | 1 |
| automidhandle | 1 | 1 |
| brushblend | 1 | 1 |
| brushfx | 1 | 1 |
| collisionnx | 1 | 1 |
| collisionnz | 1 | 1 |
| copyimage | 1 | 1 |
| drawimagerect | 1 | 1 |
| imagesoverlap | 1 | 1 |
| loadanimseq | 1 | 1 |
| rotateimage | 1 | 1 |
| scaleimage | 1 | 1 |
| tileimage | 1 | 1 |
| print | 44 | 0 |
| waitkey | 29 | 0 |
| hidepointer | 23 | 0 |
| countgfxdrivers | 18 | 0 |
| gfxdrivername | 18 | 0 |
| mousehit | 17 | 0 |
| setgfxdriver | 17 | 0 |
| getsurface | 16 | 0 |
| pickedx | 16 | 0 |
| pickedy | 16 | 0 |
| pickedz | 16 | 0 |
| countsurfaces | 15 | 0 |
| pickedsurface | 13 | 0 |
| pickedtriangle | 13 | 0 |
| vertexz | 13 | 0 |
| len | 11 | 0 |
| pickedentity | 11 | 0 |
| pickednx | 11 | 0 |
| pickedny | 11 | 0 |
| pickednz | 11 | 0 |
| pickedtime | 11 | 0 |
| seedrnd | 11 | 0 |
| countgfxmodes | 10 | 0 |
| createsprite | 9 | 0 |
| freetexture | 9 | 0 |
| getkey | 9 | 0 |
| gfxmode3d | 9 | 0 |
| mid | 9 | 0 |
| sqr | 9 | 0 |
| cameraproject | 8 | 0 |
| projectedx | 8 | 0 |
| projectedy | 8 | 0 |
| delay | 7 | 0 |
| paintmesh | 7 | 0 |
| plot | 7 | 0 |
| readfile | 7 | 0 |
| readline | 7 | 0 |
| rotatemesh | 7 | 0 |
| trianglevertex | 7 | 0 |
| closefile | 6 | 0 |
| frontbuffer | 6 | 0 |
| getchild | 6 | 0 |
| instr | 6 | 0 |
| projectedz | 6 | 0 |
| writefile | 6 | 0 |
| writeline | 6 | 0 |
| counttriangles | 5 | 0 |
| entityinview | 5 | 0 |
| tformedy | 5 | 0 |
| upper | 5 | 0 |
| vertextexcoords | 5 | 0 |
| vertexu | 5 | 0 |
| vertexv | 5 | 0 |
| brushshininess | 4 | 0 |
| chr | 4 | 0 |
| cleartexturefilters | 4 | 0 |
| commandline | 4 | 0 |
| createterrain | 4 | 0 |
| execfile | 4 | 0 |
| loadanimtexture | 4 | 0 |
| oval | 4 | 0 |
| vertexnx | 4 | 0 |
| vertexny | 4 | 0 |
| vertexnz | 4 | 0 |
| vwait | 4 | 0 |
| countchildren | 3 | 0 |
| filetype | 3 | 0 |
| line | 3 | 0 |
| locate | 3 | 0 |
| lockbuffer | 3 | 0 |
| loopsound | 3 | 0 |
| meshdepth | 3 | 0 |
| mousewait | 3 | 0 |
| playmusic | 3 | 0 |
| readpixelfast | 3 | 0 |
| right | 3 | 0 |
| rset | 3 | 0 |
| texturecoords | 3 | 0 |
| textureheight | 3 | 0 |
| texturewidth | 3 | 0 |
| trim | 3 | 0 |
| unlockbuffer | 3 | 0 |
| vertexcolor | 3 | 0 |
| writepixelfast | 3 | 0 |
| antialias | 2 | 0 |
| channelplaying | 2 | 0 |
| clearcollisions | 2 | 0 |
| clearsurface | 2 | 0 |
| colorred | 2 | 0 |
| createtimer | 2 | 0 |
| dither | 2 | 0 |
| entitybox | 2 | 0 |
| eof | 2 | 0 |
| floor | 2 | 0 |
| getcolor | 2 | 0 |
| gfxmode3dexists | 2 | 0 |
| gfxmodeexists | 2 | 0 |
| grabimage | 2 | 0 |
| joyx | 2 | 0 |
| joyy | 2 | 0 |
| maskimage | 2 | 0 |
| positionmesh | 2 | 0 |
| replace | 2 | 0 |
| savebuffer | 2 | 0 |
| texturefilter | 2 | 0 |
| vertexnormal | 2 | 0 |
| waittimer | 2 | 0 |
| atan | 1 | 0 |
| atan2 | 1 | 0 |
| brushalpha | 1 | 0 |
| channelpitch | 1 | 0 |
| channelvolume | 1 | 0 |
| closedir | 1 | 0 |
| deletefile | 1 | 0 |
| entityname | 1 | 0 |
| findsurface | 1 | 0 |
| flushmouse | 1 | 0 |
| freesound | 1 | 0 |
| freetimer | 1 | 0 |
| gfxdriver3d | 1 | 0 |
| graphicsdepth | 1 | 0 |
| imagewidth | 1 | 0 |
| joyhit | 1 | 0 |
| joyz | 1 | 0 |
| linepick | 1 | 0 |
| md2animating | 1 | 0 |
| md2animlength | 1 | 0 |
| md2animtime | 1 | 0 |
| meshesintersect | 1 | 0 |
| meshheight | 1 | 0 |
| meshwidth | 1 | 0 |
| nameentity | 1 | 0 |
| nextfile | 1 | 0 |
| readdir | 1 | 0 |
| readint | 1 | 0 |
| rectsoverlap | 1 | 0 |
| rotatetexture | 1 | 0 |
| saveimage | 1 | 0 |
| soundpitch | 1 | 0 |
| stopchannel | 1 | 0 |
| string | 1 | 0 |
| stringheight | 1 | 0 |
| terrainx | 1 | 0 |
| terrainz | 1 | 0 |
| tformnormal | 1 | 0 |
| tformvector | 1 | 0 |
| vertexblue | 1 | 0 |
| vertexgreen | 1 | 0 |
| vertexred | 1 | 0 |
| vertexw | 1 | 0 |
| writeint | 1 | 0 |

## Runtime commands no bundled program uses (189)

- accepttcpstream
- acos
- activetextures
- addmesh
- animating
- asc
- asin
- availvidmem
- banksize
- bin
- bspambientlight
- bsplighting
- bufferdirty
- calldll
- cameraprojmode
- ceil
- channelpan
- clearworld
- closemovie
- closetcpserver
- closetcpstream
- closeudpstream
- collisionsurface
- collisiontime
- collisiontriangle
- colorblue
- colorgreen
- copybank
- copyfile
- copymesh
- copypixel
- copypixelfast
- copystream
- counthostips
- createbank
- createdir
- createnetplayer
- createtcpserver
- createudpstream
- currentdate
- currentdir
- currenttime
- debuglog
- deletedir
- deletenetplayer
- deltapitch
- deltayaw
- directinputenabled
- dottedip
- drawblockrect
- drawmovie
- enabledirectinput
- entityclass
- entitypick
- entityvisible
- exp
- extractanimseq
- filepos
- filesize
- findchild
- flushjoy
- fontwidth
- freebank
- gammablue
- gammagreen
- gammared
- getbrushtexture
- getentitybrush
- getenv
- getjoy
- getmatelement
- getmouse
- getparent
- getsurfacebrush
- gfxdrivercaps3d
- graphicsbuffer
- graphicslost
- handleimage
- hex
- hostip
- hostnetgame
- hwtexunits
- imagerectcollide
- imagerectoverlap
- imagescollide
- imagexhandle
- imageyhandle
- joinnetgame
- joyhat
- joypitch
- joyroll
- joytype
- joyu
- joyudir
- joyv
- joyvdir
- joywait
- joyyaw
- joyzdir
- loadbsp
- loadbuffer
- loadermatrix
- log
- log10
- lset
- meshcullbox
- mousez
- mousezspeed
- movieheight
- movieplaying
- moviewidth
- netmsgdata
- netmsgfrom
- netmsgto
- netmsgtype
- netplayerlocal
- netplayername
- openfile
- openmovie
- opentcpstream
- origin
- pausechannel
- peekbyte
- peekfloat
- peekint
- peekshort
- playcdtrack
- pokebyte
- pokefloat
- pokeint
- pokeshort
- readavail
- readbyte
- readbytes
- readfloat
- readpixel
- readshort
- readstring
- recvnetmsg
- recvudpmsg
- resizebank
- resumechannel
- rndseed
- runtimestats
- scanline
- seekfile
- sendnetmsg
- sendudpmsg
- setanimtime
- setcubeface
- setcubemode
- setenv
- setgamma
- showpointer
- soundpan
- startnetgame
- stats3d
- stop
- stopnetgame
- systemproperty
- tan
- tcpstreamip
- tcpstreamport
- tcptimeouts
- texturename
- tformfilter
- tformimage
- totalvidmem
- trisrendered
- udpmsgip
- udpmsgport
- udpstreamip
- udpstreamport
- udptimeouts
- updategamma
- vectorpitch
- vectoryaw
- vertexalpha
- viewport
- waitjoy
- waitmouse
- wbuffer
- write
- writebyte
- writebytes
- writefloat
- writepixel
- writeshort
- writestring

## Not analysed

- `_release/help/commands/3d_examples/LoadTerrain.bb`: _release/help/commands/3d_examples/LoadTerrain.bb(2,1): Expecting end-of-file
- `_release/samples/RobHutchinson/CraftFlare/CraftFlare.bb`: _release/samples/RobHutchinson/CraftFlare/CraftFlare.bb(98,25): Expecting identifier
- `_release/samples/mak/anim/makbot/MAK-sfx.bb`: _release/samples/mak/anim/makbot/MAK-sfx.bb(42,1): Function 'animateentity' not found
