using System;

namespace Overtime
{
    internal static partial class MeridianVariantCatalog
    {
        private static readonly MeridianRoomVariant[] Data =
        {
            V(1,1,"reception","Main Reception",0,8,".........####/.........####/.pb.d..k.####/.Bw.d..K.####/.bp.f..b.####/.Bb.Wb.p.####/...p...p.TT../...bBp..wF.p./..p........../....BP.W.PB../...bp..bb.bb./............./.............",new[] {7,2,1,7,3,1,9,6,0,10,6,0},
                new MeridianUpperAnchor(MeridianUpperKind.Gallery,4,8,10,8,3,8,11,8,2.7f)),
            // Long north/south project studios meet at a transverse pin-up corridor.
            new MeridianRoomVariant(1,2,"open-office","Project Studios",0,7.5f,
                Wings(17,17,new[]{(1,0,15,6),(1,4,6,9),(10,4,7,9),(0,11,17,6)},new[]{
                    (7,5,"pbp"),(3,2,"dd...f...dd"),(3,4,"DD.......DD"),(1,6,"f"),(4,6,"dd"),
                    (11,6,"dd"),(15,6,"f"),(2,8,"dd"),(11,8,"dd"),(15,8,"p"),
                    (4,10,"ff"),(12,10,"ff"),(0,12,"p"),(10,12,"dd..p"),
                    (2,14,"bb...p...bb"),(2,3,"bb"),(13,3,"ww"),(2,7,"p"),(14,7,"b"),
                    (2,9,"ff"),(13,9,"ff"),(3,13,"dd"),(11,13,"dd"),(4,14,"dd"),(13,14,"dd")}),new[]{5,6,1,5,7,1,11,12,0,12,12,0},
                new MeridianUpperAnchor(MeridianUpperKind.Bridge,2,12,7,12,1,12,8,12,2.4f),isWing:true),
            V(1,3,"hr-wing","Human Resources Wing",1,6,"#.........#/.........../..b..w..f../.....w...../..#..w..b../..#.....b../.....w...../..d..w..d../.........../#.........#",new[] {4, 3, 1, 4, 4, 1, 5, 6, 1, 5, 7, 1}),
            V(1,4,"checkpoint","Security Checkpoint",2,6,"......./......./.w...w./...k.../...k.../.b...b./...w.../......./.......",new[] {2, 3, 1, 3, 5, 1}),
            // Foyer and lecture hall open onto the same west promenade. The back of the stage
            // separates the two wings, so both combat routes turn before reaching the theatre.
            new MeridianRoomVariant(1,5,"training","Training Theatre",1,8,
                Wings(17,18,new[]{(2,0,15,6),(0,3,7,11),(0,11,14,7)},new[]{
                    (4,2,"p.B"),(10,2,"B.p"),(13,3,"dk"),(4,4,"p.B"),(10,4,"B.p"),
                    (1,6,"p"),(4,6,"b"),(1,8,"p"),(4,8,"b"),(1,10,"p"),
                    (3,12,"bbb..bbb"),(3,14,"bbb..bbb"),(11,14,"k"),
                    (2,15,"p"),(11,15,"t")}),new[]{5,6,1,5,7,1},isWing:true),
            // Entrance and dining court turn around the solid kitchen/service core.
            new MeridianRoomVariant(1,6,"cafeteria","Staff Dining Hall",0,8,
                Wings(17,17,new[]{(2,0,15,7),(0,3,7,10),(0,11,15,6)},new[]{
                    (7,6,"pbb...p"),(3,2,"pp"),(10,2,"ddddd"),(10,3,"d...k"),(10,4,"dd..d"),
                    (2,5,"t.t"),(11,5,"b..k"),(1,7,"t.t"),(1,9,"t.t"),
                    (2,11,"p"),(6,11,"bbb"),(2,13,"t.t...t.t"),
                    (2,14,"t.t...t.t"),(12,13,"kk"),(7,2,"b"),(8,3,"b"),(8,5,"b"),
                    (1,6,"b"),(3,8,"b"),(1,10,"b"),(6,12,"bb"),(12,12,"t"),(11,14,"bb")}),new[]{11,2,0,12,2,0,5,7,1,5,8,1},
                new MeridianUpperAnchor(MeridianUpperKind.Gallery,5,5,5,10,5,4,5,11,2.45f),isWing:true),
            V(1,7,"break-room","Staff Coffee Commons",0,6.5f,
                "###........../###........../###.d..p..d../###.d.pp.dd../..p...###.d../..b...###..../..b...###..../..b.......T../..p.T..t..T../....T..t..p../............./.............",
                new[]{4,4,1,4,5,1}),
            V(1,8,"medical","Occupational Health",1,6,"##.....##/##.....##/##b...b##/....k..../..w...w../..w.w.w../....w..../........./.........",new[] {2, 4, 0, 6, 4, 0}),
            V(1,9,"print-shop","Print and Copy",2,7,"........./........./..k...K../..k...K../........./.b.K.k.b./...K.k.../........./..p...p../........./.........",null),
            V(1,10,"mailroom","Mail Sorting",2,6,"......./......./.ff..../....k../..TT.../..TT.../.b...b./..w..../......./.......",new[] {1, 6, 0, 5, 6, 0}),
            V(1,11,"legal","Legal Offices",1,6,"........./........./..d...d../..f.#.f../....#..../........./..b.w.b../..b.w.b../........./.........",new[] {3, 2, 1, 4, 6, 1, 4, 7, 1}),
            V(1,12,"exhibit","Corporate Heritage",0,8,"##.......##/#.........#/....b.p..../..b.....b../......w..../.p........./....b..b.../..t.....p../#.........#/##.......##",new[] {5, 4, 1}),
            V(1,13,"library","Technical Library",0,7,"........./........./.ff...b../......f../..ff..f../.......b./.ff....../.....ff../..b..b.../........./.........",new[] {5, 3, 1, 5, 4, 1}),
            V(1,14,"locker","Staff Lockers",2,6,"#.....#/......./.f...f./.f...f./...b.../..bbb../.f...f./.f...f./......./#.....#",null),
            V(1,15,"supply","Facilities Supply",2,8,".........../.........../..f.f.f.f../..f.f.f.f../.........../.k.f...f.k./...f...f.../.........../...........",new[] {2, 2, 0, 8, 2, 0}),
            V(1,16,"office-garden","Staff Garden",0,7,"#.......#/........./..p...b../...p...../.....p.../.b....p../..p...b../...p...../........./#.......#",null),
            V(2,1,"boardroom","Executive Boardroom",3,7,"#.........#/#.........#/...b...p.../..w..t...../..w..t...../.....t..b../.....t..b../.p........./#.........#/#.........#",new[] {2, 3, 0}),
            V(2,2,"atrium","Operations Atrium",4,10,".........../.........../.p.b...b.p./.........../...b...b.../....ppp..../....ppp..../..Pb...bP../..p.....p../.........../...........",null, new MeridianUpperAnchor(MeridianUpperKind.Gallery, 3, 3, 7, 3, 2, 3, 8, 3, 2.7f)),
            // A closed central services core divides the dispatch court. Its east balcony
            // overlooks both the intake desks and the cut-through into the north return wing.
            new MeridianRoomVariant(2,3,"dispatch","Late Dispatch",4,10,
                Wings(17,17,new[]{(3,0,14,6),(0,6,7,5),(10,6,7,5),(7,10,3,1),(0,11,12,6)},new[]{
                    (5,2,"dd"),(10,2,"bb"),(14,2,"dd"),(5,4,"DD"),(10,4,"bb"),(15,4,"p"),
                    (2,6,"dd"),(4,8,"k"),(1,8,"p"),(11,7,"p"),(15,7,"b"),(11,9,"p"),
                    (2,11,"DD"),(5,12,"kk"),(8,12,"b"),(1,13,"p"),(9,14,"dd")}),
                new[]{4,6,0,5,6,0,4,11,1},new MeridianUpperAnchor(MeridianUpperKind.Bridge,13,3,13,9,13,2,13,10,2.8f),isWing:true),
            new MeridianRoomVariant(2,4,"surveillance","Incident Control Exchange",4,9,
                Wings(17,15,new[]{(1,0,15,6),(0,4,7,7),(9,4,8,7),(0,10,16,5)},new[]{
                    (2,3,"d...d"),(4,5,"d"),(4,2,"bb"),(11,2,"dd..d"),(11,3,"DD..D"),(11,4,"dd..d"),
                    (3,7,"dd"),(3,9,"bb"),(0,6,"w"),(0,8,"w"),(11,6,"d...d"),(11,8,"d...d"),
                    (10,9,"b....w"),(2,11,"www"),(7,11,"dd...ddd"),(2,12,"bb....bb...dd"),(15,10,"w")
                }),null,new MeridianUpperAnchor(MeridianUpperKind.Bridge,13,5,13,9,13,4,13,10,2.6f),isWing:true),
            new MeridianRoomVariant(2,5,"tape-archive","Magnetic Tape Archive",3,9,
                Wings(17,17,new[]{(1,0,15,7),(0,5,7,8),(10,5,7,8),(0,11,16,6)},new[]{
                    (2,2,"fff"),(8,2,"fff"),(13,2,"bb"),(2,4,"fff"),(8,4,"fff"),(13,4,"bb"),
                    (2,6,"fff"),(11,6,"fff"),(1,8,"FFF"),(11,8,"FFF"),(1,10,"FFF"),(11,10,"FFF"),
                    (2,12,"FFF"),(10,12,"FFF"),(2,14,"bb...fff...bb"),(5,7,"b"),(5,9,"b"),(15,7,"f"),
                    (15,9,"f"),(7,11,"b")
                }),null,new MeridianUpperAnchor(MeridianUpperKind.Bridge,5,13,13,13,4,13,14,13,2.65f),isWing:true),
            V(2,6,"server","Server Room",4,8,"........./........./.k.f...k./.k.f...k./.....f.../..f..f.../..f....k./.......k./....b..../........./.........",new[] {4, 4, 1, 4, 5, 1}),
            V(2,7,"lab","Validation Laboratory",5,8,"#.........#/.........../..tt...tt../..tk...tt../.........../....ttt..../....tkt..../.b.......b./.........../#.........#",new[] {2, 2, 0, 8, 2, 0}),
            new MeridianRoomVariant(2,8,"power-hall","Power Conversion Hall",5,10,
                Wings(17,16,new[]{(1,0,15,6),(0,4,7,9),(10,4,7,8),(0,11,16,5)},new[]{
                    (3,2,"kk"),(10,2,"kk..b"),(3,3,"k"),(3,4,"kk..k"),(10,4,"kk...k"),(2,6,"kk"),
                    (2,8,"kk"),(2,10,"kk"),(11,6,"kk"),(11,8,"kk"),(11,10,"kk"),(0,7,"b"),
                    (0,9,"b"),(15,7,"b"),(15,9,"b"),(3,12,"kk....bb...kk"),(3,13,"b..b....bb..b")
                }),null,new MeridianUpperAnchor(MeridianUpperKind.Bridge,5,7,5,11,5,6,5,12,2.8f),isWing:true),
            V(2,9,"council","Executive Council",3,8,"##.......##/#.........#/.........../..p..t..p../....ttt..../....ttt..../.....t...../.p......b../.........../#.........#/##.......##",new[] {7, 4, 1, 7, 5, 1}),
            new MeridianRoomVariant(2,10,"skybridge","Skybridge Transfer Concourse",4,10,
                Wings(15,17,new[]{(2,0,11,6),(0,4,5,9),(10,4,5,9),(1,11,13,6)},new[]{
                    (3,2,"p.b...b.p"),(3,4,"p.b...b.p"),(0,6,"b..p"),(0,8,"b..p"),(0,10,"b..p"),(10,6,"p...b"),
                    (10,8,"p...b"),(10,10,"p...b"),(2,12,"pp"),(10,12,"bb"),(2,14,"b..pp..pp.b"),(5,11,"b"),
                    (9,11,"b")
                }),null,new MeridianUpperAnchor(MeridianUpperKind.Bridge,3,13,11,13,2,13,12,13,2.7f),isWing:true),
            V(2,11,"receiving","Receiving Bay",5,10,"#.......#/........./......k../......k../....b..../....b..../.....k.../.....k.../....b..../........./.........",null, new MeridianUpperAnchor(MeridianUpperKind.Ramp, 2, 3, 2, 7, 2, 2, 2, 8, 2.6f)),
            V(2,12,"lift-core","Service Lift Core",5,8,".........../.........../..b.....b../....###..../....###..../....###..../....###..../..k.....k../.........../...........",new[] {3, 3, 0, 7, 6, 0}),
            V(2,13,"broadcast","Broadcast Booths",4,7,"........./........./..ww...b./..ww..w../......w../.ww.w..../.ww.w.p../........./.........",new[] {4, 5, 1, 4, 6, 1}),
            V(2,14,"prototype","Prototype Workshop",5,10,"........./........./..tt...../..tk...../.....t.../.....k.../.tt....../.kt....../..b....../.p...b.../........./.........",null, new MeridianUpperAnchor(MeridianUpperKind.Gallery, 7, 3, 7, 7, 7, 2, 7, 8, 2.8f)),
            V(2,15,"vault","Document Vault",3,8,"........./........./..w.....b/...w...../....w..../.f...w.../.f....w../.b.....w./........./.........",new[] {3, 2, 0, 4, 3, 0, 5, 4, 0, 6, 5, 0}),
            V(2,16,"conservatory","Winter Conservatory",3,10,"##.......##/#.........#/..p.....p../...p...p.../....p.p..../.b.......b./.........../.b.......b./..p.....p../#.........#/##.......##",null, new MeridianUpperAnchor(MeridianUpperKind.Terraces, 3, 6, 7, 6, 2, 6, 8, 6, 2.6f)),
        };

        // A union of metre-grid bays (x,z,width,depth), with local rows of equipment.
        // Holes stay outside the shell; floor, wall collision, seats and routes read the same mask.
        private static string[] Wings(int columns,int rows,(int x,int z,int w,int d)[] bays,(int x,int z,string strip)[] stations)
        {
            var cells=new char[rows][];
            for(int z=0;z<rows;z++){cells[z]=new char[columns];Array.Fill(cells[z],'#');}
            foreach(var bay in bays)
                for(int z=bay.z;z<bay.z+bay.d;z++)Array.Fill(cells[z],'.',bay.x,bay.w);
            foreach(var station in stations)
                for(int i=0;i<station.strip.Length;i++){
                    if(station.strip[i]=='.')continue;
                    ref char cell=ref cells[station.z][station.x+i];
                    if(cell!='.')throw new InvalidOperationException("Office station outside its bay or overlapping.");
                    cell=station.strip[i];
                }
            return Array.ConvertAll(cells,row=>new string(row));
        }

        private static MeridianRoomVariant V(int deck,int number,string id,string title,int family,float height,
            string diagram,int[] partitions,MeridianUpperAnchor upper=default)
            => new MeridianRoomVariant(deck,number,id,title,family,height,diagram.Split('/'),partitions,upper);
    }
}
