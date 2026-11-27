Graphics3D 320,240,0,2
Function S(m,tag$)
	Print tag$+" t "+MD2AnimTime(m)+" a "+MD2Animating(m)+" l "+MD2AnimLength(m)
End Function
Function Run(m,tag$,n,e#)
	For i=1 To n
		UpdateWorld e
		S m,tag$+" "+i
	Next
End Function
Print "missing "+LoadMD2("nothere.md2")
m=LoadMD2("dragon.md2")
S m,"load"
UpdateWorld 1 : S m,"load upd"
AnimateMD2 m,1,1,0,40 : S m,"loop"
Run m,"loop",14,3.7
AnimateMD2 m,1,-1,0,40 : S m,"loopneg"
Run m,"loopneg",6,3.7
AnimateMD2 m,1,0.05,0,40 : S m,"slow"
Run m,"slow",5,1
AnimateMD2 m,2,1.5,40,46 : S m,"pp"
Run m,"pp",12,1
AnimateMD2 m,2,-0.5,40,46 : S m,"ppneg"
Run m,"ppneg",8,1
AnimateMD2 m,3,1,46,54 : S m,"once"
Run m,"once",10,1
AnimateMD2 m,3,-1.25,46,54 : S m,"onceneg"
Run m,"onceneg",8,1
AnimateMD2 m,1,1,10,5 : S m,"swap"
Run m,"swap",4,2
AnimateMD2 m,1,1,-5,500 : S m,"clamp"
Run m,"clamp",3,100
AnimateMD2 m,1,1,500,600 : S m,"beyond"
Run m,"beyond",2,1
AnimateMD2 m,1,0,10,20 : S m,"speed0"
Run m,"speed0",2,1
AnimateMD2 m,1,1,7,7 : S m,"len0"
Run m,"len0",2,1
AnimateMD2 m,0,1,0,40 : S m,"mode0"
Run m,"mode0",2,1
AnimateMD2 m,5,1,0,40 : S m,"mode5"
Run m,"mode5",3,15
AnimateMD2 m,4,-1,0,40 : S m,"mode4neg"
Run m,"mode4neg",3,1
AnimateMD2 m : S m,"default"
Run m,"default",3,100
AnimateMD2 m,1,1,0,40 : UpdateWorld 5
AnimateMD2 m,1,1,40,46,4 : S m,"trans"
Run m,"trans",7,2.5
AnimateMD2 m,1,1,0,40,3 : UpdateWorld 1
AnimateMD2 m,2,2,46,54,2.5 : S m,"trans2"
Run m,"trans2",5,1
AnimateMD2 m,3,1,0,10,0.5 : S m,"transhalf"
Run m,"transhalf",3,1
AnimateMD2 m,1,1,0,10,-3 : S m,"transneg"
Run m,"transneg",2,1
AnimateMD2 m,1,0,5,10,3 : S m,"trans speed0"
Run m,"trans speed0",4,1
AnimateMD2 m,1,1,0,40 : S m,"e"
UpdateWorld 0 : S m,"e0"
UpdateWorld -2 : S m,"eneg"
UpdateWorld -45 : S m,"eneg big"
UpdateWorld 1000 : S m,"e big"
AnimateMD2 m,2,1,0,40
UpdateWorld 100 : S m,"pp big"
UpdateWorld 0.25 : S m,"pp big2"
AnimateMD2 m,1,1,0,40 : UpdateWorld 7.5
c=CopyEntity(m)
S c,"copy"
UpdateWorld 1 : S m,"orig" : S c,"copy upd"
AnimateMD2 c,1,2,40,46 : UpdateWorld 1 : S m,"orig2" : S c,"copy2"
HideEntity m : UpdateWorld 3 : S m,"hidden" : S c,"copy3"
ShowEntity m : UpdateWorld 3 : S m,"shown"
p=CreatePivot() : e=LoadMD2("dragon.md2",p) : HideEntity p : AnimateMD2 e,1,1,0,40 : UpdateWorld 2 : S e,"hidden parent"
Print "anim "+AnimLength(m)+" "+AnimTime(m)+" "+Animating(m)
Print "class "+EntityClass(m)
End
