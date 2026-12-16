#pragma warning disable CS0162, CS0164, CS0168, CS0219
#nullable disable
// Printed by Bolt 0.1.0-preview from "main.bb".
namespace BoltGame;

using B = global::Bolt.Blitz.PrintedCode;

public sealed class T_cargo : global::Bolt.Blitz.BlitzObject
{
    public int f_body;
    public int f_kind;
    public int f_img;
    public int f_lost;
    public int f_broken;
    public int f_outframes;
    public float f_lvx;
    public float f_lvy;

    protected override bool ClearFields()
    {
        return true;
    }

    protected override object[] FieldValues() => new object[] { f_body, f_kind, f_img, f_lost, f_broken, f_outframes, f_lvx, f_lvy };
}

public sealed class T_prop : global::Bolt.Blitz.BlitzObject
{
    public int f_body;
    public int f_img;
    public int f_kind;
    public float f_x;
    public float f_y;

    protected override bool ClearFields()
    {
        return true;
    }

    protected override object[] FieldValues() => new object[] { f_body, f_img, f_kind, f_x, f_y };
}

public sealed class T_coin : global::Bolt.Blitz.BlitzObject
{
    public float f_x;
    public float f_y;
    public int f_got;

    protected override bool ClearFields()
    {
        return true;
    }

    protected override object[] FieldValues() => new object[] { f_x, f_y, f_got };
}

public sealed class T_spark : global::Bolt.Blitz.BlitzObject
{
    public float f_x;
    public float f_y;
    public float f_vx;
    public float f_vy;
    public float f_life;
    public int f_r;
    public int f_g;
    public int f_b;
    public int f_size;

    protected override bool ClearFields()
    {
        return true;
    }

    protected override object[] FieldValues() => new object[] { f_x, f_y, f_vx, f_vy, f_life, f_r, f_g, f_b, f_size };
}

public sealed class T_deco : global::Bolt.Blitz.BlitzObject
{
    public float f_x;
    public float f_y;
    public int f_img;
    public int f_layer;

    protected override bool ClearFields()
    {
        return true;
    }

    protected override object[] FieldValues() => new object[] { f_x, f_y, f_img, f_layer };
}

public sealed class T_pin2 : global::Bolt.Blitz.BlitzObject
{
    public float f_x;
    public float f_y;

    protected override bool ClearFields()
    {
        return true;
    }

    protected override object[] FieldValues() => new object[] { f_x, f_y };
}

public sealed class T_logdrop : global::Bolt.Blitz.BlitzObject
{
    public float f_triggerx;
    public float f_x;
    public float f_y;
    public int f_count;
    public int f_done;

    protected override bool ClearFields()
    {
        return true;
    }

    protected override object[] FieldValues() => new object[] { f_triggerx, f_x, f_y, f_count, f_done };
}

public static class P
{
    public static int g_gw;
    public static int g_gh;
    public static int g_winsize;
    public static int g_autotest;
    public static int g_quicktest;
    public static int g_shotmode;
    public static int g_cmdlevel;
    public static int g_tracemode;
    public static int g_nosave;
    public static string g_shotdir;
    public static float g_musicvol;
    public static float g_sfxvol;
    public static int g_coins;
    public static int g_totalcoinsearned;
    public static int g_upwheels;
    public static int g_upsprings;
    public static int g_upengine;
    public static int g_unlocked;
    public static int g_gamefinished;
    public static float g_camx;
    public static float g_camy;
    public static int g_inright;
    public static int g_inleft;
    public static int g_inboost;
    public static int g_cartfloor;
    public static int g_cartcab;
    public static int g_cartback;
    public static int g_cartarmr;
    public static int g_cartarmf;
    public static int g_cartwheelr;
    public static int g_cartwheelf;
    public static int g_cartspringr;
    public static int g_cartspringf;
    public static int g_cartpinar;
    public static int g_cartpinaf;
    public static int g_cartonground;
    public static int g_cartairframes;
    public static int g_cartupsideframes;
    public static float g_cartboost;
    public static float g_carttorque;
    public static float g_carttopspeed;
    public static float g_cartgrip;
    public static float g_cartspringhz;
    public static float g_cartspringdamp;
    public static int g_lvlnum;
    public static string g_lvlname;
    public static string g_lvlhint;
    public static int g_lvlnight;
    public static float g_lvllength;
    public static float g_lvlfinishx;
    public static float g_lvlstartx;
    public static float g_lvlstarty;
    public static float g_lvlgoldtime;
    public static float g_lvlsilvertime;
    public static float g_lvlkilly;
    public static int g_lvlsky;
    public static int g_levelframes;
    public static int g_playresult;
    public static string g_failreason;
    public static int g_cargototal;
    public static int g_cargokept;
    public static int g_cargolost;
    public static int g_coinsgot;
    public static int g_finishframes;
    public static int g_zonen;
    public static int g_gn;
    public static int g_gcursor;
    public static int g_imgfloor;
    public static int g_imgcab;
    public static int g_imgback;
    public static int g_imgarm;
    public static int g_imgwheel;
    public static int g_imgcrate;
    public static int g_imgbarrel;
    public static int g_imgglass;
    public static int g_imgplank;
    public static int g_imgseesaw;
    public static int g_imglog;
    public static int g_imgcoin;
    public static int g_imgflag;
    public static int g_imgcloud1;
    public static int g_imgcloud2;
    public static int g_imgtree;
    public static int g_imgbush;
    public static int g_imgsign;
    public static int g_imgmoon;
    public static int g_imgcraten;
    public static int g_imgbarreln;
    public static int g_imgglassn;
    public static int g_imgplankn;
    public static int g_imgseesawn;
    public static int g_imglogn;
    public static int g_fonttitle;
    public static int g_fontbig;
    public static int g_fontmed;
    public static int g_fontsmall;
    public static int g_fonttiny;
    public static int g_sndclick;
    public static int g_sndmove;
    public static int g_sndback;
    public static int g_sndthud;
    public static int g_sndclang;
    public static int g_sndglass;
    public static int g_sndcoin;
    public static int g_sndwin;
    public static int g_sndfail;
    public static int g_sndboing;
    public static int g_sndbuy;
    public static int g_sndland;
    public static int g_sndengine;
    public static int g_chengine;
    public static int g_chmusic;
    public static string g_musicfile;
    public static float g_musiclevel;
    public static int g_imgdark;
    public static int g_imgdarkw;
    public static int g_imgdarkh;
    public static float g_springbase;
    public static float g_cartpx;
    public static float g_cartpy;
    public static float g_bx;
    public static float g_by;
    public static float g_bmaxy;
    public static int g_bseed;
    public static int g_walll;
    public static int g_wallr;
    public static float g_botdefaultspeed;
    public static int g_lastboost;
    public static float g_maxglassdv;
    public static int g_stepcount;
    public static float g_hinttimer;
    public static int g_cargokindn;
    public static int g_earncargo;
    public static int g_earnpickup;
    public static int g_earnmedal;
    public static int g_benchmode;
    public static int g_benchdrop;
    public static int g_fontmenu;
    public static int g_menuact;
    public static int g_menucount;
    public static int g_scrframes;
    public static int g_ingame;
    public static int g_backon;
    public static int g_backframes;
    public static int g_loadshotdone;
    public static int g_credcount;
    public static int g_mainsel;
    public static int g_picfloor;
    public static int g_piccab;
    public static int g_picback;
    public static float g_pics;
    public static int g_tcr;
    public static int g_tcg;
    public static int g_tcb;
    public static int g_resmedal;
    public static int g_rescoins;
    public static int g_resnewbest;
    public static float g_restime;
    public static int[] a_bestmedal;
    public static float[] a_besttime;
    public static int[] a_bestcargo;
    public static float[] a_zonex0;
    public static float[] a_zonex1;
    public static float[] a_zonespeed;
    public static int[] a_zoneboost;
    public static float[] a_gx;
    public static float[] a_gy;
    public static int[] a_gline;
    public static int[] a_bayer;
    public static int[] a_cargokinds;
    public static string[] a_menuitem;
    public static float[] a_polyx;
    public static float[] a_polyy;
    public static float[] a_polys;
    public static string[] a_credline;
    public static global::Bolt.Blitz.BlitzObjectList l_cargo;
    public static global::Bolt.Blitz.BlitzObjectList l_prop;
    public static global::Bolt.Blitz.BlitzObjectList l_coin;
    public static global::Bolt.Blitz.BlitzObjectList l_spark;
    public static global::Bolt.Blitz.BlitzObjectList l_deco;
    public static global::Bolt.Blitz.BlitzObjectList l_pin2;
    public static global::Bolt.Blitz.BlitzObjectList l_logdrop;
    public static global::Bolt.Blitz.BlitzData data;

    public static void NewRun()
    {
        g_gw = default;
        g_gh = default;
        g_winsize = default;
        g_autotest = default;
        g_quicktest = default;
        g_shotmode = default;
        g_cmdlevel = default;
        g_tracemode = default;
        g_nosave = default;
        g_shotdir = "";
        g_musicvol = default;
        g_sfxvol = default;
        g_coins = default;
        g_totalcoinsearned = default;
        g_upwheels = default;
        g_upsprings = default;
        g_upengine = default;
        g_unlocked = default;
        g_gamefinished = default;
        g_camx = default;
        g_camy = default;
        g_inright = default;
        g_inleft = default;
        g_inboost = default;
        g_cartfloor = default;
        g_cartcab = default;
        g_cartback = default;
        g_cartarmr = default;
        g_cartarmf = default;
        g_cartwheelr = default;
        g_cartwheelf = default;
        g_cartspringr = default;
        g_cartspringf = default;
        g_cartpinar = default;
        g_cartpinaf = default;
        g_cartonground = default;
        g_cartairframes = default;
        g_cartupsideframes = default;
        g_cartboost = default;
        g_carttorque = default;
        g_carttopspeed = default;
        g_cartgrip = default;
        g_cartspringhz = default;
        g_cartspringdamp = default;
        g_lvlnum = default;
        g_lvlname = "";
        g_lvlhint = "";
        g_lvlnight = default;
        g_lvllength = default;
        g_lvlfinishx = default;
        g_lvlstartx = default;
        g_lvlstarty = default;
        g_lvlgoldtime = default;
        g_lvlsilvertime = default;
        g_lvlkilly = default;
        g_lvlsky = default;
        g_levelframes = default;
        g_playresult = default;
        g_failreason = "";
        g_cargototal = default;
        g_cargokept = default;
        g_cargolost = default;
        g_coinsgot = default;
        g_finishframes = default;
        g_zonen = default;
        g_gn = default;
        g_gcursor = default;
        g_imgfloor = default;
        g_imgcab = default;
        g_imgback = default;
        g_imgarm = default;
        g_imgwheel = default;
        g_imgcrate = default;
        g_imgbarrel = default;
        g_imgglass = default;
        g_imgplank = default;
        g_imgseesaw = default;
        g_imglog = default;
        g_imgcoin = default;
        g_imgflag = default;
        g_imgcloud1 = default;
        g_imgcloud2 = default;
        g_imgtree = default;
        g_imgbush = default;
        g_imgsign = default;
        g_imgmoon = default;
        g_imgcraten = default;
        g_imgbarreln = default;
        g_imgglassn = default;
        g_imgplankn = default;
        g_imgseesawn = default;
        g_imglogn = default;
        g_fonttitle = default;
        g_fontbig = default;
        g_fontmed = default;
        g_fontsmall = default;
        g_fonttiny = default;
        g_sndclick = default;
        g_sndmove = default;
        g_sndback = default;
        g_sndthud = default;
        g_sndclang = default;
        g_sndglass = default;
        g_sndcoin = default;
        g_sndwin = default;
        g_sndfail = default;
        g_sndboing = default;
        g_sndbuy = default;
        g_sndland = default;
        g_sndengine = default;
        g_chengine = default;
        g_chmusic = default;
        g_musicfile = "";
        g_musiclevel = default;
        g_imgdark = default;
        g_imgdarkw = default;
        g_imgdarkh = default;
        g_springbase = default;
        g_cartpx = default;
        g_cartpy = default;
        g_bx = default;
        g_by = default;
        g_bmaxy = default;
        g_bseed = default;
        g_walll = default;
        g_wallr = default;
        g_botdefaultspeed = default;
        g_lastboost = default;
        g_maxglassdv = default;
        g_stepcount = default;
        g_hinttimer = default;
        g_cargokindn = default;
        g_earncargo = default;
        g_earnpickup = default;
        g_earnmedal = default;
        g_benchmode = default;
        g_benchdrop = default;
        g_fontmenu = default;
        g_menuact = default;
        g_menucount = default;
        g_scrframes = default;
        g_ingame = default;
        g_backon = default;
        g_backframes = default;
        g_loadshotdone = default;
        g_credcount = default;
        g_mainsel = default;
        g_picfloor = default;
        g_piccab = default;
        g_picback = default;
        g_pics = default;
        g_tcr = default;
        g_tcg = default;
        g_tcb = default;
        g_resmedal = default;
        g_rescoins = default;
        g_resnewbest = default;
        g_restime = default;
        a_bestmedal = new int[0];
        a_besttime = new float[0];
        a_bestcargo = new int[0];
        a_zonex0 = new float[0];
        a_zonex1 = new float[0];
        a_zonespeed = new float[0];
        a_zoneboost = new int[0];
        a_gx = new float[0];
        a_gy = new float[0];
        a_gline = new int[0];
        a_bayer = new int[0];
        a_cargokinds = new int[0];
        a_menuitem = new string[0];
        a_polyx = new float[0];
        a_polyy = new float[0];
        a_polys = new float[0];
        a_credline = new string[0];
        var handles = new global::Bolt.Blitz.BlitzObjectHandles();
        l_cargo = new global::Bolt.Blitz.BlitzObjectList(handles);
        l_prop = new global::Bolt.Blitz.BlitzObjectList(handles);
        l_coin = new global::Bolt.Blitz.BlitzObjectList(handles);
        l_spark = new global::Bolt.Blitz.BlitzObjectList(handles);
        l_deco = new global::Bolt.Blitz.BlitzObjectList(handles);
        l_pin2 = new global::Bolt.Blitz.BlitzObjectList(handles);
        l_logdrop = new global::Bolt.Blitz.BlitzObjectList(handles);
        data = new global::Bolt.Blitz.BlitzData(new object[] {
            0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5,
        });
    }

    public static void Main_()
    {
        unchecked
        {
            int v0_i = default;
            int t1 = default;
            int v2_n = default;
            v0_i = default(int);
            v2_n = default(int);
            if (!B.HasStack())
            {
                throw B.StackOverflow();
            }
            P.g_gw = 1280;
            P.g_gh = 720;
            P.g_winsize = 1;
            P.g_autotest = 0;
            P.g_quicktest = 0;
            P.g_shotmode = 0;
            P.g_cmdlevel = 0;
            P.g_tracemode = 0;
            P.g_nosave = 0;
            P.g_shotdir = "";
            P.g_musicvol = 0.7f;
            P.g_sfxvol = 0.8f;
            P.g_coins = 0;
            P.g_totalcoinsearned = 0;
            P.g_upwheels = 0;
            P.g_upsprings = 0;
            P.g_upengine = 0;
            P.g_unlocked = 1;
            P.g_gamefinished = 0;
            B.Statement = 43;
            P.a_bestmedal = global::System.Array.Empty<int>();
            P.a_bestmedal = B.NewArray<int>(8 + 1);
            B.Statement = 44;
            P.a_besttime = global::System.Array.Empty<float>();
            P.a_besttime = B.NewArray<float>(8 + 1);
            B.Statement = 45;
            P.a_bestcargo = global::System.Array.Empty<int>();
            P.a_bestcargo = B.NewArray<int>(8 + 1);
            P.g_cartboost = 1f;
            B.Statement = 92;
            P.a_zonex0 = global::System.Array.Empty<float>();
            P.a_zonex0 = B.NewArray<float>(64 + 1);
            B.Statement = 93;
            P.a_zonex1 = global::System.Array.Empty<float>();
            P.a_zonex1 = B.NewArray<float>(64 + 1);
            B.Statement = 94;
            P.a_zonespeed = global::System.Array.Empty<float>();
            P.a_zonespeed = B.NewArray<float>(64 + 1);
            B.Statement = 95;
            P.a_zoneboost = global::System.Array.Empty<int>();
            P.a_zoneboost = B.NewArray<int>(64 + 1);
            P.g_zonen = 0;
            B.Statement = 98;
            P.a_gx = global::System.Array.Empty<float>();
            P.a_gx = B.NewArray<float>(1500 + 1);
            B.Statement = 99;
            P.a_gy = global::System.Array.Empty<float>();
            P.a_gy = B.NewArray<float>(1500 + 1);
            B.Statement = 100;
            P.a_gline = global::System.Array.Empty<int>();
            P.a_gline = B.NewArray<int>(1500 + 1);
            P.g_gn = 0;
            P.g_gcursor = 0;
            B.Statement = 173;
            P.a_bayer = global::System.Array.Empty<int>();
            P.a_bayer = B.NewArray<int>(15 + 1);
            P.g_springbase = 4.3f;
            P.g_botdefaultspeed = 320f;
            B.Statement = 253;
            P.a_cargokinds = global::System.Array.Empty<int>();
            P.a_cargokinds = B.NewArray<int>(12 + 1);
            P.g_cargokindn = 0;
            P.g_menuact = 0;
            P.g_menucount = 0;
            B.Statement = 311;
            P.a_menuitem = global::System.Array.Empty<string>();
            P.a_menuitem = B.NewArray<string>(15 + 1);
            P.g_scrframes = 0;
            P.g_ingame = 0;
            P.g_backon = 0;
            P.g_backframes = 0;
            P.g_loadshotdone = 0;
            B.Statement = 335;
            P.a_polyx = global::System.Array.Empty<float>();
            P.a_polyx = B.NewArray<float>(15 + 1);
            B.Statement = 336;
            P.a_polyy = global::System.Array.Empty<float>();
            P.a_polyy = B.NewArray<float>(15 + 1);
            B.Statement = 337;
            P.a_polys = global::System.Array.Empty<float>();
            P.a_polys = B.NewArray<float>(15 + 1);
            B.Statement = 338;
            P.a_credline = global::System.Array.Empty<string>();
            P.a_credline = B.NewArray<string>(255 + 1);
            P.g_credcount = 0;
            P.g_mainsel = 0;
            P.g_pics = 1f;
            B.Statement = 392;
            P.F_readcommandline();
            v0_i = 1;
            goto L0;
            L1: ;
            B.Statement = 394;
            P.a_bestmedal[v0_i] = 0;
            B.Statement = 395;
            P.a_besttime[v0_i] = 0f;
            B.Statement = 396;
            P.a_bestcargo[v0_i] = 0;
            v0_i = v0_i + 1;
            L0: ;
            if (!(v0_i > 8)) goto L1;
            if (!(P.g_autotest != 0)) goto L2;
            P.g_unlocked = 8;
            P.g_coins = 0;
            P.g_upwheels = 0;
            P.g_upsprings = 0;
            P.g_upengine = 0;
            goto L3;
            L2: ;
            B.Statement = 404;
            P.F_loadsettings();
            B.Statement = 405;
            P.F_loadprogress();
            L3: ;
            B.Statement = 406;
            P.F_opendisplay();
            B.Statement = 407;
            global::Bolt.Blitz.MathCommands.SeedRnd(B.Runtime, global::Bolt.Blitz.SystemCommands.MilliSecs(B.Runtime));
            B.Statement = 408;
            P.F_logoscreen();
            B.Statement = 409;
            P.F_authorscreen();
            B.Statement = 410;
            P.F_drawloading("Painting the cart", 0.1f);
            B.Statement = 411;
            P.F_makeimages();
            B.Statement = 412;
            P.F_drawloading("Tuning the engine", 0.45f);
            B.Statement = 413;
            P.F_loadaudio();
            B.Statement = 414;
            P.F_drawloading("Reading the credits", 0.7f);
            B.Statement = 415;
            P.F_readcredits();
            B.Statement = 416;
            P.F_drawloading("Ready", 1f);
            if (!(P.g_autotest != 0)) goto L4;
            B.Statement = 418;
            P.F_runautotest();
            B.Statement = 419;
            P.F_quitgame();
            L4: ;
            if (!(P.g_cmdlevel > 0)) goto L5;
            B.Statement = 421;
            P.F_playfrom(P.g_cmdlevel);
            L5: ;
            B.Statement = 422;
            P.F_playtune("country/menu.mp3");
            L6: ;
            B.Statement = 424;
            switch (P.F_mainmenu())
            {
                case 1: goto L7;
                case 2: goto L8;
                case 3: goto L9;
                case 4: goto L10;
                case 5: goto L11;
                case 6: case -1: goto L12;
            }
            goto L13;
            L7: ;
            B.Statement = 425;
            P.F_playfrom(B.At(P.F_nextleveltoplay(), 425));
            goto L13;
            L8: ;
            B.Statement = 426;
            v2_n = P.F_levelselect();
            if (!(v2_n > 0)) goto L14;
            B.Statement = 428;
            P.F_playfrom(v2_n);
            L14: ;
            goto L13;
            L9: ;
            B.Statement = 429;
            P.F_garagescreen();
            goto L13;
            L10: ;
            B.Statement = 430;
            P.F_settingsscreen();
            goto L13;
            L11: ;
            B.Statement = 431;
            P.F_creditsscreen();
            goto L13;
            L12: ;
            B.Statement = 432;
            if (!(P.F_confirm("Quit Cargo Hill?") != 0)) goto L15;
            B.Statement = 433;
            P.F_quitgame();
            L15: ;
            goto L13;
            L13: ;
            goto L6;
        }
    }

    public static int F_loadsfx(string v0_name)
    {
        unchecked
        {
            string v1_f = default;
            int t2 = default;
            v1_f = "";
            t2 = default(int);
            v1_f = "media/" + v0_name;
            B.Statement = 440;
            if (!(global::Bolt.Blitz.FileCommands.FileType(B.Runtime, v1_f) != 1)) goto L0;
            t2 = 0;
            goto L1;
            L0: ;
            B.Statement = 442;
            t2 = global::Bolt.Blitz.AudioCommands.LoadSound(B.Runtime, v1_f);
            goto L1;
            L1: ;
            return t2;
        }
    }

    public static int F_loadaudio()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            B.Statement = 443;
            P.g_sndclick = P.F_loadsfx("interface-sounds/click.ogg");
            B.Statement = 444;
            P.g_sndmove = P.F_loadsfx("interface-sounds/move.ogg");
            B.Statement = 445;
            P.g_sndback = P.F_loadsfx("interface-sounds/back.ogg");
            B.Statement = 446;
            P.g_sndthud = P.F_loadsfx("100-cc0-sfx-2/wood.ogg");
            B.Statement = 447;
            P.g_sndclang = P.F_loadsfx("100-cc0-sfx-2/metal.ogg");
            B.Statement = 448;
            P.g_sndglass = P.F_loadsfx("100-cc0-sfx/glass.ogg");
            B.Statement = 449;
            P.g_sndcoin = P.F_loadsfx("512-sound-effects/coin.wav");
            B.Statement = 450;
            P.g_sndwin = P.F_loadsfx("512-sound-effects/complete.wav");
            B.Statement = 451;
            P.g_sndfail = P.F_loadsfx("512-sound-effects/fail.wav");
            B.Statement = 452;
            P.g_sndboing = P.F_loadsfx("100-cc0-sfx/boing.ogg");
            P.g_sndbuy = P.g_sndcoin;
            B.Statement = 454;
            P.g_sndengine = P.F_loadsfx("engine/engine.wav");
            if (!(P.g_sndengine != 0)) goto L0;
            B.Statement = 456;
            global::Bolt.Blitz.AudioCommands.LoopSound(B.Runtime, P.g_sndengine);
            L0: ;
            return t0;
        }
    }

    public static int F_playsfx(int v0_s, float v1_vol)
    {
        unchecked
        {
            int t2 = default;
            int v3_ch = default;
            float t4 = default;
            int t5 = default;
            float t6 = default;
            t2 = default(int);
            v3_ch = default(int);
            if (!(((v0_s == 0 ? 1 : 0) | (P.g_sfxvol <= 0.001f ? 1 : 0)) != 0)) goto L0;
            t2 = 0;
            goto L1;
            L0: ;
            B.Statement = 459;
            v3_ch = global::Bolt.Blitz.AudioCommands.PlaySound(B.Runtime, v0_s);
            B.Statement = 460;
            t4 = B.At(P.F_min(1f, v1_vol * P.g_sfxvol), 460);
            t5 = v3_ch;
            global::Bolt.Blitz.AudioCommands.ChannelVolume(B.Runtime, t5, t4);
            t2 = v3_ch;
            goto L1;
            L1: ;
            return t2;
        }
    }

    public static int F_enginesound(float v0_rate, int v1_ongas)
    {
        unchecked
        {
            int t2 = default;
            float v3_v = default;
            t2 = default(int);
            v3_v = default(float);
            if (!(P.g_sndengine == 0)) goto L0;
            t2 = default(int);
            goto L1;
            L0: ;
            if (!(P.g_chengine == 0)) goto L2;
            B.Statement = 465;
            P.g_chengine = global::Bolt.Blitz.AudioCommands.PlaySound(B.Runtime, P.g_sndengine);
            L2: ;
            if (!(P.g_chengine == 0)) goto L3;
            t2 = default(int);
            goto L1;
            L3: ;
            B.Statement = 468;
            v0_rate = P.F_clamp(v0_rate, 0f, 1.3f);
            v3_v = 0.18f + 0.12f * (float)v1_ongas;
            B.Statement = 470;
            global::Bolt.Blitz.AudioCommands.ChannelVolume(B.Runtime, P.g_chengine, v3_v * P.g_sfxvol);
            B.Statement = 471;
            global::Bolt.Blitz.AudioCommands.ChannelPitch(B.Runtime, P.g_chengine, global::Bolt.Blitz.BlitzConvert.ToInt(22050f * (0.8f + v0_rate * 0.9f)));
            L1: ;
            return t2;
        }
    }

    public static int F_stopengine()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            if (!(P.g_chengine != 0)) goto L0;
            B.Statement = 473;
            global::Bolt.Blitz.AudioCommands.StopChannel(B.Runtime, P.g_chengine);
            P.g_chengine = 0;
            L0: ;
            return t0;
        }
    }

    public static int F_playtune(string v0_file)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            if (!(((v0_file == P.g_musicfile ? 1 : 0) & (P.g_chmusic != 0 ? 1 : 0)) != 0)) goto L0;
            t1 = default(int);
            goto L1;
            L0: ;
            if (!(P.g_chmusic != 0)) goto L2;
            B.Statement = 478;
            global::Bolt.Blitz.AudioCommands.StopChannel(B.Runtime, P.g_chmusic);
            P.g_chmusic = 0;
            L2: ;
            P.g_musicfile = v0_file;
            if (!(v0_file == "")) goto L3;
            t1 = default(int);
            goto L1;
            L3: ;
            B.Statement = 483;
            if (!(global::Bolt.Blitz.FileCommands.FileType(B.Runtime, "media/" + v0_file) != 1)) goto L4;
            t1 = default(int);
            goto L1;
            L4: ;
            B.Statement = 485;
            P.g_chmusic = global::Bolt.Blitz.AudioCommands.PlayMusic(B.Runtime, "media/" + v0_file);
            if (!(P.g_chmusic != 0)) goto L5;
            B.Statement = 487;
            global::Bolt.Blitz.AudioCommands.ChannelVolume(B.Runtime, P.g_chmusic, P.g_musicvol * 0.6f);
            L5: ;
            L1: ;
            return t1;
        }
    }

    public static int F_updatemusic()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            if (!(P.g_chmusic == 0)) goto L0;
            t0 = default(int);
            goto L1;
            L0: ;
            B.Statement = 490;
            if (!(global::Bolt.Blitz.AudioCommands.ChannelPlaying(B.Runtime, P.g_chmusic) == 0)) goto L2;
            B.Statement = 491;
            P.g_chmusic = global::Bolt.Blitz.AudioCommands.PlayMusic(B.Runtime, "media/" + P.g_musicfile);
            L2: ;
            if (!(P.g_chmusic != 0)) goto L3;
            B.Statement = 493;
            global::Bolt.Blitz.AudioCommands.ChannelVolume(B.Runtime, P.g_chmusic, P.g_musicvol * 0.6f);
            L3: ;
            L1: ;
            return t0;
        }
    }

    public static string F_leveltune(int v0_n)
    {
        unchecked
        {
            string t1 = default;
            t1 = "";
            if (!(v0_n == 7)) goto L0;
            t1 = "moongate/night.mp3";
            goto L1;
            L0: ;
            B.Statement = 496;
            if (!(B.Modulo(v0_n, 2) == 1)) goto L2;
            t1 = "banjo-something/level1.mp3";
            goto L1;
            L2: ;
            t1 = "backfoot/level2.mp3";
            goto L1;
            L1: ;
            return t1;
        }
    }

    public static int F_newimage(int v0_w, int v1_h)
    {
        unchecked
        {
            int v2_i = default;
            int t3 = default;
            v2_i = default(int);
            t3 = default(int);
            B.Statement = 499;
            v2_i = global::Bolt.Blitz.ImageCommands.CreateImage(B.Runtime, v0_w, v1_h, 1);
            B.Statement = 500;
            global::Bolt.Blitz.GraphicsCommands.SetBuffer(B.Runtime, global::Bolt.Blitz.ImageCommands.ImageBuffer(B.Runtime, v2_i, 0));
            B.Statement = 501;
            global::Bolt.Blitz.GraphicsCommands.ClsColor(B.Runtime, 0, 0, 0);
            B.Statement = 502;
            global::Bolt.Blitz.GraphicsCommands.Cls(B.Runtime);
            t3 = v2_i;
            goto L0;
            L0: ;
            return t3;
        }
    }

    public static int F_box(int v0_x, int v1_y, int v2_w, int v3_h, int v4_r, int v5_g, int v6_b)
    {
        unchecked
        {
            int t7 = default;
            t7 = default(int);
            B.Statement = 504;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v4_r * 0.55f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v5_g * 0.55f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_b * 0.55f));
            B.Statement = 505;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v0_x, v1_y, v2_w, v3_h, 1);
            B.Statement = 506;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, v4_r, v5_g, v6_b);
            B.Statement = 507;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v0_x + 2, v1_y + 2, v2_w - 4, v3_h - 4, 1);
            return t7;
        }
    }

    public static int F_loadart(string v0_name, int v1_w, int v2_h)
    {
        unchecked
        {
            string v3_f = default;
            int t4 = default;
            int v5_i = default;
            v3_f = "";
            t4 = default(int);
            v5_i = default(int);
            v3_f = "media/" + v0_name;
            B.Statement = 509;
            if (!(global::Bolt.Blitz.FileCommands.FileType(B.Runtime, v3_f) != 1)) goto L0;
            t4 = 0;
            goto L1;
            L0: ;
            B.Statement = 511;
            v5_i = global::Bolt.Blitz.ImageCommands.LoadImage(B.Runtime, v3_f);
            if (!(v5_i == 0)) goto L2;
            t4 = 0;
            goto L1;
            L2: ;
            B.Statement = 514;
            if (!(((global::Bolt.Blitz.ImageCommands.ImageWidth(B.Runtime, v5_i) != v1_w ? 1 : 0) | (global::Bolt.Blitz.ImageCommands.ImageHeight(B.Runtime, v5_i) != v2_h ? 1 : 0)) != 0)) goto L3;
            B.Statement = 515;
            global::Bolt.Blitz.ImageCommands.ResizeImage(B.Runtime, v5_i, (float)v1_w, (float)v2_h);
            L3: ;
            t4 = v5_i;
            goto L1;
            L1: ;
            return t4;
        }
    }

    public static int F_makeimages()
    {
        unchecked
        {
            int v0_i = default;
            float v1_a = default;
            int t2 = default;
            int t3 = default;
            int v4_yy = default;
            int v5_xx = default;
            int t6 = default;
            int t7 = default;
            int t8 = default;
            int t9 = default;
            int t10 = default;
            int t11 = default;
            int t12 = default;
            v0_i = default(int);
            v1_a = default(float);
            v4_yy = default(int);
            v5_xx = default(int);
            t12 = default(int);
            B.Statement = 517;
            P.g_imgfloor = P.F_newimage(160, 12);
            B.Statement = 518;
            P.F_box(0, 0, 160, 12, 190, 60, 50);
            B.Statement = 519;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 230, 200, 80);
            B.Statement = 520;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 6, 4, 148, 2, 1);
            B.Statement = 521;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgfloor);
            B.Statement = 522;
            P.g_imgcab = P.F_newimage(34, 44);
            B.Statement = 523;
            P.F_box(0, 0, 34, 44, 200, 64, 52);
            B.Statement = 524;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 150, 210, 240);
            B.Statement = 525;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 6, 6, 22, 16, 1);
            B.Statement = 526;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 230, 245, 255);
            B.Statement = 527;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 8, 8, 6, 4, 1);
            B.Statement = 528;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 245, 200, 70);
            B.Statement = 529;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 26, 30, 6, 6, 1);
            B.Statement = 530;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgcab);
            B.Statement = 531;
            P.g_imgback = P.F_newimage(8, 28);
            B.Statement = 532;
            P.F_box(0, 0, 8, 28, 170, 52, 44);
            B.Statement = 533;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgback);
            B.Statement = 534;
            P.g_imgarm = P.F_newimage(40, 6);
            B.Statement = 535;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 60, 60, 70);
            B.Statement = 536;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 0, 0, 40, 6, 1);
            B.Statement = 537;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 110, 110, 120);
            B.Statement = 538;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 1, 1, 38, 2, 1);
            B.Statement = 539;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgarm);
            B.Statement = 540;
            P.g_imgwheel = P.F_newimage(48, 48);
            B.Statement = 541;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 40, 40, 44);
            B.Statement = 542;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 0, 0, 48, 48, 1);
            B.Statement = 543;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 25, 25, 28);
            B.Statement = 544;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 4, 4, 40, 40, 0);
            B.Statement = 545;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 170, 170, 180);
            B.Statement = 546;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 12, 12, 24, 24, 1);
            B.Statement = 547;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 90, 90, 100);
            B.Statement = 548;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 19, 19, 10, 10, 1);
            B.Statement = 549;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 210, 210, 220);
            B.Statement = 550;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 23, 12, 2, 8, 1);
            B.Statement = 551;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 23, 28, 2, 8, 1);
            B.Statement = 552;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 12, 23, 8, 2, 1);
            B.Statement = 553;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 28, 23, 8, 2, 1);
            B.Statement = 554;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 64, 64, 70);
            v0_i = 0;
            goto L0;
            L1: ;
            v1_a = (float)v0_i * 22.5f;
            B.Statement = 557;
            t2 = global::Bolt.Blitz.BlitzConvert.ToInt(24f + global::Bolt.Blitz.MathCommands.Sin(v1_a) * 22f - 1f);
            t3 = global::Bolt.Blitz.BlitzConvert.ToInt(24f + global::Bolt.Blitz.MathCommands.Cos(v1_a) * 22f - 1f);
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, t3, t2, 3, 3, 1);
            v0_i = v0_i + 1;
            L0: ;
            if (!(v0_i > 15)) goto L1;
            B.Statement = 559;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgwheel);
            B.Statement = 560;
            P.g_imgcrate = P.F_loadart("physics-assets/crate.png", 30, 30);
            if (!(P.g_imgcrate == 0)) goto L2;
            B.Statement = 562;
            P.g_imgcrate = P.F_newimage(30, 30);
            B.Statement = 563;
            P.F_box(0, 0, 30, 30, 205, 140, 70);
            B.Statement = 564;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 140, 90, 40);
            B.Statement = 565;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, 3, 3, 26, 26);
            B.Statement = 566;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, 4, 3, 27, 26);
            B.Statement = 567;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 2, 13, 26, 3, 1);
            L2: ;
            B.Statement = 568;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgcrate);
            P.g_imgbarrel = 0;
            if (!(P.g_imgbarrel == 0)) goto L3;
            B.Statement = 571;
            P.g_imgbarrel = P.F_newimage(24, 32);
            B.Statement = 572;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 120, 70, 35);
            B.Statement = 573;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 2, 0, 20, 32, 1);
            B.Statement = 574;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 0, 3, 24, 26, 1);
            B.Statement = 575;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 160, 100, 50);
            B.Statement = 576;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 4, 2, 16, 28, 1);
            B.Statement = 577;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 90, 90, 100);
            B.Statement = 578;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 0, 7, 24, 3, 1);
            B.Statement = 579;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 0, 22, 24, 3, 1);
            L3: ;
            B.Statement = 580;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgbarrel);
            P.g_imgglass = 0;
            if (!(P.g_imgglass == 0)) goto L4;
            B.Statement = 583;
            P.g_imgglass = P.F_newimage(28, 28);
            B.Statement = 584;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 120, 170, 200);
            B.Statement = 585;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 0, 0, 28, 28, 1);
            B.Statement = 586;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 175, 220, 240);
            B.Statement = 587;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 2, 2, 24, 24, 1);
            B.Statement = 588;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 235, 250, 255);
            B.Statement = 589;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, 5, 20, 20, 5);
            B.Statement = 590;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, 6, 21, 21, 6);
            B.Statement = 591;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, 12, 22, 22, 12);
            B.Statement = 592;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 230, 90, 80);
            B.Statement = 593;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 9, 11, 10, 6, 1);
            L4: ;
            B.Statement = 594;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgglass);
            B.Statement = 595;
            P.g_imgplank = P.F_newimage(52, 10);
            B.Statement = 596;
            P.F_box(0, 0, 52, 10, 160, 110, 60);
            B.Statement = 597;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 120, 80, 40);
            B.Statement = 598;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 4, 4, 44, 1, 1);
            B.Statement = 599;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 80, 80, 90);
            B.Statement = 600;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 3, 3, 4, 4, 1);
            B.Statement = 601;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 45, 3, 4, 4, 1);
            B.Statement = 602;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgplank);
            B.Statement = 603;
            P.g_imgseesaw = P.F_newimage(360, 14);
            B.Statement = 604;
            P.F_box(0, 0, 360, 14, 150, 100, 55);
            B.Statement = 605;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 110, 70, 35);
            v0_i = 1;
            goto L5;
            L6: ;
            B.Statement = 607;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v0_i * 40, 2, 2, 10, 1);
            v0_i = v0_i + 1;
            L5: ;
            if (!(v0_i > 8)) goto L6;
            B.Statement = 609;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgseesaw);
            B.Statement = 610;
            P.g_imglog = P.F_newimage(20, 20);
            B.Statement = 611;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 110, 70, 40);
            B.Statement = 612;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 0, 0, 20, 20, 1);
            B.Statement = 613;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 200, 160, 100);
            B.Statement = 614;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 2, 2, 16, 16, 1);
            B.Statement = 615;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 160, 115, 70);
            B.Statement = 616;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 6, 6, 8, 8, 0);
            B.Statement = 617;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 120, 80, 45);
            B.Statement = 618;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 9, 2, 2, 5, 1);
            B.Statement = 619;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imglog);
            B.Statement = 620;
            P.g_imgcoin = P.F_loadart("platformer-pack/coin.png", 32, 32);
            if (!(P.g_imgcoin == 0)) goto L7;
            B.Statement = 622;
            P.g_imgcoin = P.F_newimage(24, 24);
            B.Statement = 623;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 200, 140, 20);
            B.Statement = 624;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 0, 0, 24, 24, 1);
            B.Statement = 625;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 210, 60);
            B.Statement = 626;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 2, 2, 20, 20, 1);
            B.Statement = 627;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 240, 150);
            B.Statement = 628;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 10, 6, 4, 12, 1);
            L7: ;
            B.Statement = 629;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgcoin);
            B.Statement = 630;
            P.g_imgflag = P.F_newimage(70, 110);
            B.Statement = 631;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 90, 90, 100);
            B.Statement = 632;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 2, 0, 5, 110, 1);
            v4_yy = 0;
            goto L8;
            L9: ;
            v5_xx = 0;
            goto L10;
            L11: ;
            B.Statement = 635;
            if (!(B.Modulo(v5_xx + v4_yy, 2) == 0)) goto L12;
            B.Statement = 636;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 245, 245, 245);
            goto L13;
            L12: ;
            B.Statement = 637;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 30, 30, 34);
            L13: ;
            B.Statement = 638;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 8 + v5_xx * 10, 4 + v4_yy * 10, 10, 10, 1);
            v5_xx = v5_xx + 1;
            L10: ;
            if (!(v5_xx > 5)) goto L11;
            v4_yy = v4_yy + 1;
            L8: ;
            if (!(v4_yy > 3)) goto L9;
            B.Statement = 641;
            global::Bolt.Blitz.ImageCommands.HandleImage(B.Runtime, P.g_imgflag, 4, 110);
            B.Statement = 642;
            P.g_imgsign = P.F_newimage(64, 70);
            B.Statement = 643;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 120, 80, 40);
            B.Statement = 644;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 29, 30, 6, 40, 1);
            B.Statement = 645;
            P.F_box(0, 0, 64, 34, 225, 185, 90);
            B.Statement = 646;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 120, 70, 30);
            B.Statement = 647;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 14, 15, 30, 4, 1);
            B.Statement = 648;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, 44, 9, 52, 17);
            B.Statement = 649;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, 44, 25, 52, 17);
            B.Statement = 650;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, 44, 10, 51, 17);
            B.Statement = 651;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, 44, 24, 51, 17);
            B.Statement = 652;
            global::Bolt.Blitz.ImageCommands.HandleImage(B.Runtime, P.g_imgsign, 32, 70);
            B.Statement = 653;
            P.g_imgcloud1 = P.F_loadart("background-elements/cloud1.png", 200, 119);
            if (!(P.g_imgcloud1 == 0)) goto L14;
            B.Statement = 655;
            P.g_imgcloud1 = P.F_drawcloud(200, 90);
            L14: ;
            B.Statement = 656;
            P.g_imgcloud2 = P.F_loadart("background-elements/cloud3.png", 160, 95);
            if (!(P.g_imgcloud2 == 0)) goto L15;
            B.Statement = 658;
            P.g_imgcloud2 = P.F_drawcloud(150, 70);
            L15: ;
            B.Statement = 659;
            P.g_imgtree = P.F_loadart("background-elements/tree1.png", 76, 165);
            if (!(P.g_imgtree == 0)) goto L16;
            B.Statement = 661;
            P.g_imgtree = P.F_newimage(90, 150);
            B.Statement = 662;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 110, 75, 45);
            B.Statement = 663;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 40, 80, 10, 70, 1);
            B.Statement = 664;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 60, 140, 70);
            B.Statement = 665;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 5, 10, 80, 90, 1);
            B.Statement = 666;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 80, 170, 85);
            B.Statement = 667;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 20, 18, 45, 45, 1);
            L16: ;
            B.Statement = 668;
            t6 = global::Bolt.Blitz.ImageCommands.ImageWidth(B.Runtime, P.g_imgtree) >> 1;
            t7 = global::Bolt.Blitz.ImageCommands.ImageHeight(B.Runtime, P.g_imgtree);
            t8 = P.g_imgtree;
            global::Bolt.Blitz.ImageCommands.HandleImage(B.Runtime, t8, t6, t7);
            B.Statement = 669;
            P.g_imgbush = P.F_loadart("background-elements/bush1.png", 90, 45);
            if (!(P.g_imgbush == 0)) goto L17;
            B.Statement = 671;
            P.g_imgbush = P.F_newimage(80, 44);
            B.Statement = 672;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 60, 135, 70);
            B.Statement = 673;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 0, 10, 50, 34, 1);
            B.Statement = 674;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 28, 4, 52, 40, 1);
            B.Statement = 675;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 85, 165, 85);
            B.Statement = 676;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 34, 8, 22, 14, 1);
            L17: ;
            B.Statement = 677;
            t9 = global::Bolt.Blitz.ImageCommands.ImageWidth(B.Runtime, P.g_imgbush) >> 1;
            t10 = global::Bolt.Blitz.ImageCommands.ImageHeight(B.Runtime, P.g_imgbush);
            t11 = P.g_imgbush;
            global::Bolt.Blitz.ImageCommands.HandleImage(B.Runtime, t11, t9, t10);
            B.Statement = 678;
            P.g_imgmoon = P.F_loadart("background-elements/moon.png", 78, 80);
            if (!(P.g_imgmoon == 0)) goto L18;
            B.Statement = 680;
            P.g_imgmoon = P.F_newimage(80, 80);
            B.Statement = 681;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 240, 240, 215);
            B.Statement = 682;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 0, 0, 80, 80, 1);
            B.Statement = 683;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 215, 215, 190);
            B.Statement = 684;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 18, 20, 16, 16, 1);
            B.Statement = 685;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 46, 44, 12, 12, 1);
            B.Statement = 686;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 50, 16, 9, 9, 1);
            L18: ;
            B.Statement = 687;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgmoon);
            B.Statement = 688;
            P.g_imgcraten = P.F_darkcopy(P.g_imgcrate, 0.5f);
            B.Statement = 689;
            P.g_imgbarreln = P.F_darkcopy(P.g_imgbarrel, 0.5f);
            B.Statement = 690;
            P.g_imgglassn = P.F_darkcopy(P.g_imgglass, 0.6f);
            B.Statement = 691;
            P.g_imgplankn = P.F_darkcopy(P.g_imgplank, 0.45f);
            B.Statement = 692;
            P.g_imgseesawn = P.F_darkcopy(P.g_imgseesaw, 0.45f);
            B.Statement = 693;
            P.g_imglogn = P.F_darkcopy(P.g_imglog, 0.45f);
            B.Statement = 694;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgcraten);
            B.Statement = 695;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgbarreln);
            B.Statement = 696;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgglassn);
            B.Statement = 697;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgplankn);
            B.Statement = 698;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgseesawn);
            B.Statement = 699;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imglogn);
            B.Statement = 700;
            global::Bolt.Blitz.GraphicsCommands.SetBuffer(B.Runtime, global::Bolt.Blitz.GraphicsCommands.BackBuffer(B.Runtime));
            return t12;
        }
    }

    public static int F_drawcloud(int v0_w, int v1_h)
    {
        unchecked
        {
            int v2_i = default;
            int t3 = default;
            v2_i = default(int);
            t3 = default(int);
            B.Statement = 701;
            v2_i = P.F_newimage(v0_w, v1_h);
            B.Statement = 702;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 225, 235, 245);
            B.Statement = 703;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, 0, global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_h * 0.35f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_w * 0.5f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_h * 0.6f), 1);
            B.Statement = 704;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_w * 0.25f), 0, global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_w * 0.5f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_h * 0.9f), 1);
            B.Statement = 705;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_w * 0.5f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_h * 0.25f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_w * 0.5f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_h * 0.7f), 1);
            B.Statement = 706;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 250, 252, 255);
            B.Statement = 707;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_w * 0.3f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_h * 0.08f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_w * 0.35f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_h * 0.5f), 1);
            t3 = v2_i;
            goto L0;
            L0: ;
            return t3;
        }
    }

    public static int F_darkcopy(int v0_src, float v1_f)
    {
        unchecked
        {
            int v2_i = default;
            int v3_w = default;
            int v4_h = default;
            int v5_buf = default;
            int v6_y = default;
            int v7_x = default;
            int v8_c = default;
            int v9_r = default;
            int v10_g = default;
            int v11_b = default;
            int t12 = default;
            v2_i = default(int);
            v3_w = default(int);
            v4_h = default(int);
            v5_buf = default(int);
            v6_y = default(int);
            v7_x = default(int);
            v8_c = default(int);
            v9_r = default(int);
            v10_g = default(int);
            v11_b = default(int);
            t12 = default(int);
            B.Statement = 709;
            v2_i = global::Bolt.Blitz.ImageCommands.CopyImage(B.Runtime, v0_src);
            B.Statement = 710;
            v3_w = global::Bolt.Blitz.ImageCommands.ImageWidth(B.Runtime, v2_i);
            B.Statement = 711;
            v4_h = global::Bolt.Blitz.ImageCommands.ImageHeight(B.Runtime, v2_i);
            B.Statement = 712;
            v5_buf = global::Bolt.Blitz.ImageCommands.ImageBuffer(B.Runtime, v2_i, 0);
            B.Statement = 713;
            global::Bolt.Blitz.PixelCommands.LockBuffer(B.Runtime, v5_buf);
            v6_y = 0;
            goto L0;
            L1: ;
            v7_x = 0;
            goto L2;
            L3: ;
            B.Statement = 716;
            v8_c = global::Bolt.Blitz.PixelCommands.ReadPixelFast(B.Runtime, v7_x, v6_y, v5_buf) & 16777215;
            if (!(v8_c != 0)) goto L4;
            v9_r = global::Bolt.Blitz.BlitzConvert.ToInt((float)((int)((uint)v8_c >> 16) & 255) * v1_f);
            v10_g = global::Bolt.Blitz.BlitzConvert.ToInt((float)((int)((uint)v8_c >> 8) & 255) * v1_f);
            v11_b = global::Bolt.Blitz.BlitzConvert.ToInt((float)(v8_c & 255) * v1_f);
            if (!(v9_r + v10_g + v11_b == 0)) goto L5;
            v11_b = 1;
            L5: ;
            B.Statement = 723;
            global::Bolt.Blitz.PixelCommands.WritePixelFast(B.Runtime, v7_x, v6_y, -16777216 | v9_r << 16 | v10_g << 8 | v11_b, v5_buf);
            L4: ;
            v7_x = v7_x + 1;
            L2: ;
            if (!(v7_x > v3_w - 1)) goto L3;
            v6_y = v6_y + 1;
            L0: ;
            if (!(v6_y > v4_h - 1)) goto L1;
            B.Statement = 726;
            global::Bolt.Blitz.PixelCommands.UnlockBuffer(B.Runtime, v5_buf);
            t12 = v2_i;
            goto L6;
            L6: ;
            return t12;
        }
    }

    public static int F_makenightimage()
    {
        unchecked
        {
            int t0 = default;
            int v1_i = default;
            int t2 = default;
            int v3_buf = default;
            int v4_cx = default;
            int v5_cy = default;
            int v6_dark = default;
            int v7_y = default;
            float v8_dy = default;
            int v9_x = default;
            float v10_dx = default;
            float v11_light = default;
            float v12_r2 = default;
            float v13_inbeam = default;
            float v14_ang = default;
            float t15 = default;
            float v16_t = default;
            int v17_br = default;
            int v18_bg = default;
            int v19_bb = default;
            t0 = default(int);
            v1_i = default(int);
            v3_buf = default(int);
            v4_cx = default(int);
            v5_cy = default(int);
            v6_dark = default(int);
            v7_y = default(int);
            v8_dy = default(float);
            v9_x = default(int);
            v10_dx = default(float);
            v11_light = default(float);
            v12_r2 = default(float);
            v13_inbeam = default(float);
            v14_ang = default(float);
            v16_t = default(float);
            v17_br = default(int);
            v18_bg = default(int);
            v19_bb = default(int);
            if (!(((P.g_imgdark != 0 ? 1 : 0) & (P.g_imgdarkw == P.g_gw * 2 ? 1 : 0) & (P.g_imgdarkh == P.g_gh * 2 ? 1 : 0)) != 0)) goto L0;
            t0 = default(int);
            goto L1;
            L0: ;
            if (!(P.g_imgdark != 0)) goto L2;
            B.Statement = 731;
            global::Bolt.Blitz.ImageCommands.FreeImage(B.Runtime, P.g_imgdark);
            L2: ;
            B.Statement = 732;
            P.data.Restore(0);
            v1_i = 0;
            goto L3;
            L4: ;
            B.Statement = 734;
            t2 = P.data.ReadInt();
            P.a_bayer[v1_i] = t2;
            v1_i = v1_i + 1;
            L3: ;
            if (!(v1_i > 15)) goto L4;
            P.g_imgdarkw = P.g_gw * 2;
            P.g_imgdarkh = P.g_gh * 2;
            B.Statement = 738;
            P.g_imgdark = global::Bolt.Blitz.ImageCommands.CreateImage(B.Runtime, P.g_imgdarkw, P.g_imgdarkh, 1);
            B.Statement = 739;
            v3_buf = global::Bolt.Blitz.ImageCommands.ImageBuffer(B.Runtime, P.g_imgdark, 0);
            B.Statement = 740;
            global::Bolt.Blitz.GraphicsCommands.SetBuffer(B.Runtime, v3_buf);
            B.Statement = 741;
            global::Bolt.Blitz.GraphicsCommands.ClsColor(B.Runtime, 0, 0, 0);
            B.Statement = 742;
            global::Bolt.Blitz.GraphicsCommands.Cls(B.Runtime);
            B.Statement = 743;
            global::Bolt.Blitz.PixelCommands.LockBuffer(B.Runtime, v3_buf);
            v4_cx = P.g_imgdarkw >> 1;
            v5_cy = P.g_imgdarkh >> 1;
            v6_dark = -16118756;
            v7_y = 0;
            goto L5;
            L6: ;
            v8_dy = (float)(v7_y - v5_cy);
            v9_x = 0;
            goto L7;
            L8: ;
            v10_dx = (float)(v9_x - v4_cx);
            v11_light = 0f;
            v12_r2 = v10_dx * v10_dx + v8_dy * v8_dy;
            if (!(v12_r2 < 67600f)) goto L9;
            B.Statement = 754;
            v11_light = 1f - P.F_smoothstep(120f, 260f, global::Bolt.Blitz.MathCommands.Sqr(v12_r2));
            L9: ;
            v13_inbeam = 0f;
            if (!(((!(v10_dx <= 40f) ? 1 : 0) & (v10_dx < 900f ? 1 : 0)) != 0)) goto L10;
            B.Statement = 757;
            v14_ang = B.Abs(global::Bolt.Blitz.MathCommands.ATan2(v8_dy - v10_dx * 0.12f, v10_dx));
            if (!(v14_ang < 26f)) goto L11;
            B.Statement = 759;
            v13_inbeam = (1f - B.At(P.F_smoothstep(14f, 26f, v14_ang), 759)) * (1f - P.F_smoothstep(300f, 900f, v10_dx));
            if (!!(v13_inbeam <= v11_light)) goto L12;
            v11_light = v13_inbeam;
            L12: ;
            L11: ;
            L10: ;
            B.Statement = 762;
            v16_t = ((float)P.a_bayer[(v7_y & 3) * 4 + (v9_x & 3)] + 0.5f) / 16f;
            if (!(v16_t < 0.82f * (1f - v11_light))) goto L13;
            B.Statement = 764;
            global::Bolt.Blitz.PixelCommands.WritePixelFast(B.Runtime, v9_x, v7_y, v6_dark, v3_buf);
            goto L14;
            L13: ;
            if (!(((!(v16_t <= 0.9f) ? 1 : 0) & (!(v13_inbeam <= 0.03f) ? 1 : 0)) != 0)) goto L15;
            v17_br = global::Bolt.Blitz.BlitzConvert.ToInt(10f + 190f * v13_inbeam);
            v18_bg = global::Bolt.Blitz.BlitzConvert.ToInt(12f + 176f * v13_inbeam);
            v19_bb = global::Bolt.Blitz.BlitzConvert.ToInt(28f + 92f * v13_inbeam);
            B.Statement = 769;
            global::Bolt.Blitz.PixelCommands.WritePixelFast(B.Runtime, v9_x, v7_y, -16777216 | v17_br << 16 | v18_bg << 8 | v19_bb, v3_buf);
            L15: ;
            L14: ;
            v9_x = v9_x + 1;
            L7: ;
            if (!(v9_x > P.g_imgdarkw - 1)) goto L8;
            v7_y = v7_y + 1;
            L5: ;
            if (!(v7_y > P.g_imgdarkh - 1)) goto L6;
            B.Statement = 772;
            global::Bolt.Blitz.PixelCommands.UnlockBuffer(B.Runtime, v3_buf);
            B.Statement = 773;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_imgdark);
            B.Statement = 774;
            global::Bolt.Blitz.GraphicsCommands.SetBuffer(B.Runtime, global::Bolt.Blitz.GraphicsCommands.BackBuffer(B.Runtime));
            L1: ;
            return t0;
        }
    }

    public static float F_smoothstep(float v0_e0, float v1_e1, float v2_v)
    {
        unchecked
        {
            float v3_t = default;
            float t4 = default;
            v3_t = default(float);
            t4 = default(float);
            v3_t = (v2_v - v0_e0) / (v1_e1 - v0_e0);
            if (!(v3_t < 0f)) goto L0;
            t4 = 0f;
            goto L1;
            L0: ;
            if (!!(v3_t <= 1f)) goto L2;
            t4 = 1f;
            goto L1;
            L2: ;
            t4 = v3_t * v3_t * (3f - 2f * v3_t);
            goto L1;
            L1: ;
            return t4;
        }
    }

    public static int F_applyupgrades()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            switch (P.g_upengine)
            {
                case 0: goto L0;
                case 1: goto L1;
                case 2: goto L2;
            }
            P.g_carttorque = 1.7f;
            P.g_carttopspeed = 640f;
            goto L3;
            L0: ;
            P.g_carttorque = 1f;
            P.g_carttopspeed = 430f;
            goto L3;
            L1: ;
            P.g_carttorque = 1.22f;
            P.g_carttopspeed = 500f;
            goto L3;
            L2: ;
            P.g_carttorque = 1.45f;
            P.g_carttopspeed = 570f;
            goto L3;
            L3: ;
            switch (P.g_upwheels)
            {
                case 0: goto L4;
                case 1: goto L5;
                case 2: goto L6;
            }
            P.g_cartgrip = 2.5f;
            goto L7;
            L4: ;
            P.g_cartgrip = 0.9f;
            goto L7;
            L5: ;
            P.g_cartgrip = 1.3f;
            goto L7;
            L6: ;
            P.g_cartgrip = 1.8f;
            goto L7;
            L7: ;
            switch (P.g_upsprings)
            {
                case 0: goto L8;
                case 1: goto L9;
                case 2: goto L10;
            }
            P.g_cartspringhz = P.g_springbase * 1.3f;
            P.g_cartspringdamp = 0.8f;
            goto L11;
            L8: ;
            P.g_cartspringhz = P.g_springbase;
            P.g_cartspringdamp = 0.15f;
            goto L11;
            L9: ;
            P.g_cartspringhz = P.g_springbase * 1.1f;
            P.g_cartspringdamp = 0.35f;
            goto L11;
            L10: ;
            P.g_cartspringhz = P.g_springbase * 1.2f;
            P.g_cartspringdamp = 0.55f;
            goto L11;
            L11: ;
            return t0;
        }
    }

    public static int F_cartpoint(float v0_x, float v1_y, float v2_a, float v3_lx, float v4_ly)
    {
        unchecked
        {
            float t5 = default;
            float t6 = default;
            int t7 = default;
            t7 = default(int);
            B.Statement = 804;
            P.g_cartpx = P.Seq(t5 = v3_lx * global::Bolt.Blitz.MathCommands.Cos(v2_a), v0_x + t5) - v4_ly * global::Bolt.Blitz.MathCommands.Sin(v2_a);
            B.Statement = 805;
            P.g_cartpy = P.Seq(t6 = v3_lx * global::Bolt.Blitz.MathCommands.Sin(v2_a), v1_y + t6) + v4_ly * global::Bolt.Blitz.MathCommands.Cos(v2_a);
            return t7;
        }
    }

    public static int F_makecart(float v0_x, float v1_y)
    {
        unchecked
        {
            float v2_travel = default;
            float t3 = default;
            float t4 = default;
            float t5 = default;
            int t6 = default;
            int t7 = default;
            float t8 = default;
            float t9 = default;
            float t10 = default;
            float t11 = default;
            int t12 = default;
            int t13 = default;
            int t14 = default;
            v2_travel = default(float);
            t14 = default(int);
            B.Statement = 806;
            P.F_applyupgrades();
            B.Statement = 807;
            P.g_cartfloor = global::Bolt.Blitz.BodyCommands.CreateBody(B.Runtime, P.g_imgfloor, 2f, 3);
            B.Statement = 808;
            global::Bolt.Blitz.BodyCommands.PositionBody(B.Runtime, P.g_cartfloor, v0_x, v1_y);
            B.Statement = 809;
            P.g_cartcab = global::Bolt.Blitz.BodyCommands.CreateBody(B.Runtime, P.g_imgcab, 1.5f, 3);
            B.Statement = 810;
            global::Bolt.Blitz.BodyCommands.PositionBody(B.Runtime, P.g_cartcab, v0_x + 63f, v1_y - 28f);
            B.Statement = 811;
            P.g_cartback = global::Bolt.Blitz.BodyCommands.CreateBody(B.Runtime, P.g_imgback, 1f, 3);
            B.Statement = 812;
            global::Bolt.Blitz.BodyCommands.PositionBody(B.Runtime, P.g_cartback, v0_x - 76f, v1_y - 20f);
            B.Statement = 813;
            global::Bolt.Blitz.BodyCommands.CreateBodyWeld(B.Runtime, P.g_cartcab, P.g_cartfloor);
            B.Statement = 814;
            global::Bolt.Blitz.BodyCommands.CreateBodyWeld(B.Runtime, P.g_cartback, P.g_cartfloor);
            B.Statement = 815;
            global::Bolt.Blitz.BodyCommands.BodyFriction(B.Runtime, P.g_cartfloor, 0.9f);
            B.Statement = 816;
            global::Bolt.Blitz.BodyCommands.BodyFriction(B.Runtime, P.g_cartback, 0.6f);
            B.Statement = 817;
            global::Bolt.Blitz.BodyCommands.BodyFriction(B.Runtime, P.g_cartcab, 0.6f);
            B.Statement = 818;
            P.g_cartarmr = P.F_makearm(v0_x - 34f, v1_y + 8f, v0_x - 60f, v1_y + 40f);
            B.Statement = 819;
            P.g_cartarmf = P.F_makearm(v0_x + 34f, v1_y + 8f, v0_x + 60f, v1_y + 40f);
            B.Statement = 820;
            P.g_cartpinar = global::Bolt.Blitz.BodyCommands.CreateBodyPin(B.Runtime, P.g_cartarmr, P.g_cartfloor, v0_x - 34f, v1_y + 8f);
            B.Statement = 821;
            P.g_cartpinaf = global::Bolt.Blitz.BodyCommands.CreateBodyPin(B.Runtime, P.g_cartarmf, P.g_cartfloor, v0_x + 34f, v1_y + 8f);
            v2_travel = 13f;
            B.Statement = 823;
            global::Bolt.Blitz.BodyCommands.BodyJointLimits(B.Runtime, P.g_cartpinar, -v2_travel, v2_travel + 2f);
            B.Statement = 824;
            global::Bolt.Blitz.BodyCommands.BodyJointLimits(B.Runtime, P.g_cartpinaf, -v2_travel - 2f, v2_travel);
            B.Statement = 825;
            P.g_cartwheelr = global::Bolt.Blitz.BodyCommands.CreateBody(B.Runtime, P.g_imgwheel, 1.2f, 1);
            B.Statement = 826;
            global::Bolt.Blitz.BodyCommands.PositionBody(B.Runtime, P.g_cartwheelr, v0_x - 60f, v1_y + 40f);
            B.Statement = 827;
            P.g_cartwheelf = global::Bolt.Blitz.BodyCommands.CreateBody(B.Runtime, P.g_imgwheel, 1.2f, 1);
            B.Statement = 828;
            global::Bolt.Blitz.BodyCommands.PositionBody(B.Runtime, P.g_cartwheelf, v0_x + 60f, v1_y + 40f);
            B.Statement = 829;
            global::Bolt.Blitz.BodyCommands.CreateBodyPin(B.Runtime, P.g_cartwheelr, P.g_cartarmr, v0_x - 60f, v1_y + 40f);
            B.Statement = 830;
            global::Bolt.Blitz.BodyCommands.CreateBodyPin(B.Runtime, P.g_cartwheelf, P.g_cartarmf, v0_x + 60f, v1_y + 40f);
            B.Statement = 831;
            global::Bolt.Blitz.BodyCommands.BodyFriction(B.Runtime, P.g_cartwheelr, P.g_cartgrip);
            B.Statement = 832;
            global::Bolt.Blitz.BodyCommands.BodyFriction(B.Runtime, P.g_cartwheelf, P.g_cartgrip);
            B.Statement = 833;
            P.g_cartspringr = P.Seq(P.Seq(P.Seq(P.Seq(P.Seq(t3 = B.At(P.F_dist(v0_x - 60f, v1_y + 40f, v0_x - 76f, v1_y - 20f), 833) + 3f, t4 = P.g_cartspringhz), t5 = P.g_cartspringdamp), t6 = P.g_cartback), t7 = P.g_cartwheelr), global::Bolt.Blitz.BodyCommands.CreateBodySpring(B.Runtime, t7, t6, t3, t4, t5));
            B.Statement = 834;
            P.g_cartspringf = P.Seq(P.Seq(P.Seq(P.Seq(P.Seq(t9 = B.At(P.F_dist(v0_x + 60f, v1_y + 40f, v0_x + 63f, v1_y - 28f), 834) + 3f, t10 = P.g_cartspringhz), t11 = P.g_cartspringdamp), t12 = P.g_cartcab), t13 = P.g_cartwheelf), global::Bolt.Blitz.BodyCommands.CreateBodySpring(B.Runtime, t13, t12, t9, t10, t11));
            P.g_cartonground = 0;
            P.g_cartairframes = 0;
            P.g_cartupsideframes = 0;
            P.g_cartboost = 1f;
            return t14;
        }
    }

    public static int F_makearm(float v0_px, float v1_py, float v2_wx, float v3_wy)
    {
        unchecked
        {
            int v4_b = default;
            float t5 = default;
            int t6 = default;
            int t7 = default;
            v4_b = default(int);
            t7 = default(int);
            B.Statement = 839;
            v4_b = global::Bolt.Blitz.BodyCommands.CreateBody(B.Runtime, P.g_imgarm, 0.3f, 3);
            B.Statement = 840;
            global::Bolt.Blitz.BodyCommands.PositionBody(B.Runtime, v4_b, (v0_px + v2_wx) / 2f, (v1_py + v3_wy) / 2f);
            B.Statement = 841;
            t5 = global::Bolt.Blitz.MathCommands.ATan2(v3_wy - v1_py, v2_wx - v0_px);
            t6 = v4_b;
            global::Bolt.Blitz.BodyCommands.RotateBody(B.Runtime, t6, t5);
            B.Statement = 842;
            global::Bolt.Blitz.BodyCommands.BodyFriction(B.Runtime, v4_b, 0.2f);
            t7 = v4_b;
            goto L0;
            L0: ;
            return t7;
        }
    }

    public static float F_dist(float v0_x1, float v1_y1, float v2_x2, float v3_y2)
    {
        unchecked
        {
            float t4 = default;
            t4 = default(float);
            B.Statement = 844;
            t4 = global::Bolt.Blitz.MathCommands.Sqr((v2_x2 - v0_x1) * (v2_x2 - v0_x1) + (v3_y2 - v1_y1) * (v3_y2 - v1_y1));
            goto L0;
            L0: ;
            return t4;
        }
    }

    public static int F_freecart()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            if (!(P.g_cartfloor == 0)) goto L0;
            t0 = default(int);
            goto L1;
            L0: ;
            B.Statement = 847;
            global::Bolt.Blitz.BodyCommands.FreeBody(B.Runtime, P.g_cartwheelr);
            B.Statement = 848;
            global::Bolt.Blitz.BodyCommands.FreeBody(B.Runtime, P.g_cartwheelf);
            B.Statement = 849;
            global::Bolt.Blitz.BodyCommands.FreeBody(B.Runtime, P.g_cartarmr);
            B.Statement = 850;
            global::Bolt.Blitz.BodyCommands.FreeBody(B.Runtime, P.g_cartarmf);
            B.Statement = 851;
            global::Bolt.Blitz.BodyCommands.FreeBody(B.Runtime, P.g_cartcab);
            B.Statement = 852;
            global::Bolt.Blitz.BodyCommands.FreeBody(B.Runtime, P.g_cartback);
            B.Statement = 853;
            global::Bolt.Blitz.BodyCommands.FreeBody(B.Runtime, P.g_cartfloor);
            P.g_cartfloor = 0;
            L1: ;
            return t0;
        }
    }

    public static float F_cartspeed()
    {
        unchecked
        {
            float t0 = default;
            t0 = default(float);
            B.Statement = 855;
            t0 = global::Bolt.Blitz.BodyCommands.BodyVelocityX(B.Runtime, P.g_cartfloor);
            goto L0;
            L0: ;
            return t0;
        }
    }

    public static int F_wheeltouches(int v0_w)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            B.Statement = 856;
            t1 = global::Bolt.Blitz.BodyCommands.CountBodyCollisions(B.Runtime, v0_w) > 0 ? 1 : 0;
            goto L0;
            L0: ;
            return t1;
        }
    }

    public static int F_drivecart()
    {
        unchecked
        {
            int v0_touchr = default;
            int v1_touchf = default;
            int v2_flying = default;
            float v3_throttle = default;
            float v4_a = default;
            float v5_v = default;
            float v6_tq = default;
            int v7_boosting = default;
            float v8_react = default;
            int t9 = default;
            float t10 = default;
            float t11 = default;
            int t12 = default;
            float v13_k = default;
            float t14 = default;
            int t15 = default;
            int t16 = default;
            v0_touchr = default(int);
            v1_touchf = default(int);
            v2_flying = default(int);
            v3_throttle = default(float);
            v4_a = default(float);
            v5_v = default(float);
            v6_tq = default(float);
            v7_boosting = default(int);
            v8_react = default(float);
            v13_k = default(float);
            t16 = default(int);
            B.Statement = 857;
            v0_touchr = P.F_wheeltouches(P.g_cartwheelr);
            B.Statement = 858;
            v1_touchf = P.F_wheeltouches(P.g_cartwheelf);
            if (!((v0_touchr | v1_touchf) != 0)) goto L0;
            if (!(P.g_cartairframes > 24)) goto L1;
            B.Statement = 861;
            P.F_playsfx(P.g_sndboing, 0.6f);
            L1: ;
            P.g_cartonground = 1;
            P.g_cartairframes = 0;
            goto L2;
            L0: ;
            P.g_cartonground = 0;
            P.g_cartairframes = P.g_cartairframes + 1;
            L2: ;
            v2_flying = P.g_cartairframes > 6 ? 1 : 0;
            v3_throttle = 0f;
            if (!(P.g_inright != 0)) goto L3;
            v3_throttle = v3_throttle + 1f;
            L3: ;
            if (!(P.g_inleft != 0)) goto L4;
            v3_throttle = v3_throttle - 1f;
            L4: ;
            B.Statement = 872;
            v4_a = global::Bolt.Blitz.BodyCommands.BodyAngle(B.Runtime, P.g_cartfloor);
            B.Statement = 873;
            v5_v = P.F_cartspeed();
            v6_tq = 56000f * P.g_carttorque;
            v7_boosting = 0;
            if (!((P.g_inboost & (!(P.g_cartboost <= 0.01f) ? 1 : 0) & (!(v3_throttle < 0f) ? 1 : 0)) != 0)) goto L5;
            v7_boosting = 1;
            P.g_cartboost = P.g_cartboost - 0.006666667f;
            if (!(P.g_cartboost < 0f)) goto L6;
            P.g_cartboost = 0f;
            L6: ;
            goto L7;
            L5: ;
            if (!(P.g_inboost == 0)) goto L8;
            P.g_cartboost = P.g_cartboost + 0.0016666667f;
            if (!!(P.g_cartboost <= 1f)) goto L9;
            P.g_cartboost = 1f;
            L9: ;
            L8: ;
            L7: ;
            B.Statement = 885;
            v8_react = (float)(B.At(P.F_drivewheel(P.g_cartwheelr, v3_throttle, v6_tq), 885) + P.F_drivewheel(P.g_cartwheelf, v3_throttle, v6_tq));
            if (!(v7_boosting != 0)) goto L10;
            B.Statement = 887;
            t10 = global::Bolt.Blitz.MathCommands.Sin(v4_a) * 2600f;
            t11 = global::Bolt.Blitz.MathCommands.Cos(v4_a) * 2600f;
            t12 = P.g_cartfloor;
            global::Bolt.Blitz.BodyCommands.ForceBody(B.Runtime, t12, t11, t10, global::System.BitConverter.Int32BitsToSingle(-4194304), global::System.BitConverter.Int32BitsToSingle(-4194304));
            L10: ;
            if (!(v2_flying != 0)) goto L11;
            if (!B.FloatNotEqual(v3_throttle, 0f)) goto L12;
            B.Statement = 890;
            P.F_torquebody(P.g_cartfloor, -v3_throttle * 72000f);
            L12: ;
            goto L13;
            L11: ;
            v13_k = 0.45f;
            if (!(v8_react < 0f)) goto L14;
            v13_k = 0.12f;
            L14: ;
            B.Statement = 894;
            P.F_torquebody(P.g_cartfloor, -v8_react * v13_k);
            L13: ;
            if (!((v2_flying & (B.FloatEqual(v3_throttle, 0f) ? 1 : 0)) != 0)) goto L15;
            B.Statement = 896;
            t14 = global::Bolt.Blitz.BodyCommands.BodySpin(B.Runtime, P.g_cartfloor) * 0.985f;
            t15 = P.g_cartfloor;
            global::Bolt.Blitz.BodyCommands.SpinBody(B.Runtime, t15, t14);
            L15: ;
            B.Statement = 897;
            if (!(((!(B.Abs(v4_a) <= 110f) ? 1 : 0) & ((global::Bolt.Blitz.BodyCommands.CountBodyCollisions(B.Runtime, P.g_cartcab) > 0 ? 1 : 0) | (global::Bolt.Blitz.BodyCommands.CountBodyCollisions(B.Runtime, P.g_cartfloor) > 0 ? 1 : 0) | (global::Bolt.Blitz.BodyCommands.CountBodyCollisions(B.Runtime, P.g_cartback) > 0 ? 1 : 0))) != 0)) goto L16;
            P.g_cartupsideframes = P.g_cartupsideframes + 1;
            goto L17;
            L16: ;
            if (!!(B.Abs(v4_a) <= 140f)) goto L18;
            P.g_cartupsideframes = P.g_cartupsideframes + 1;
            goto L19;
            L18: ;
            P.g_cartupsideframes = 0;
            L19: ;
            L17: ;
            t16 = v7_boosting;
            goto L20;
            L20: ;
            return t16;
        }
    }

    public static int F_torquebody(int v0_b, float v1_t)
    {
        unchecked
        {
            float v2_x = default;
            float v3_y = default;
            float v4_f = default;
            int t5 = default;
            v2_x = default(float);
            v3_y = default(float);
            v4_f = default(float);
            t5 = default(int);
            B.Statement = 903;
            v2_x = global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, v0_b);
            B.Statement = 904;
            v3_y = global::Bolt.Blitz.BodyCommands.BodyY(B.Runtime, v0_b);
            v4_f = v1_t / 40f;
            B.Statement = 906;
            global::Bolt.Blitz.BodyCommands.ForceBody(B.Runtime, v0_b, 0f, v4_f, v2_x + 20f, v3_y);
            B.Statement = 907;
            global::Bolt.Blitz.BodyCommands.ForceBody(B.Runtime, v0_b, 0f, -v4_f, v2_x - 20f, v3_y);
            return t5;
        }
    }

    public static int F_drivewheel(int v0_w, float v1_throttle, float v2_tq)
    {
        unchecked
        {
            float v3_spin = default;
            float v4_surf = default;
            float v5_t = default;
            float t6 = default;
            int t7 = default;
            v3_spin = default(float);
            v4_surf = default(float);
            v5_t = default(float);
            t7 = default(int);
            B.Statement = 908;
            v3_spin = global::Bolt.Blitz.BodyCommands.BodySpin(B.Runtime, v0_w);
            v4_surf = v3_spin * 3.1415927f / 180f * 24f;
            v5_t = 0f;
            if (!!(v1_throttle <= 0f)) goto L0;
            if (!(v4_surf < P.g_carttopspeed)) goto L1;
            B.Statement = 913;
            v5_t = P.Seq(t6 = P.F_min(1f, (P.g_carttopspeed - v4_surf) / 120f), v2_tq * t6);
            L1: ;
            goto L2;
            L0: ;
            if (!(v1_throttle < 0f)) goto L3;
            if (!!(v4_surf <= 20f)) goto L4;
            v5_t = -v2_tq * 1.6f;
            goto L5;
            L4: ;
            if (!!(v4_surf <= -P.g_carttopspeed * 0.45f)) goto L6;
            v5_t = -v2_tq * 0.7f;
            L6: ;
            L5: ;
            goto L7;
            L3: ;
            if (!!(B.Abs(v4_surf) <= 5f)) goto L8;
            v5_t = -B.Sgn(v4_surf) * v2_tq * 0.06f;
            L8: ;
            L7: ;
            L2: ;
            if (!B.FloatNotEqual(v5_t, 0f)) goto L9;
            B.Statement = 922;
            P.F_torquebody(v0_w, v5_t);
            L9: ;
            t7 = global::Bolt.Blitz.BlitzConvert.ToInt(v5_t);
            goto L10;
            L10: ;
            return t7;
        }
    }

    public static float F_min(float v0_a, float v1_b)
    {
        unchecked
        {
            float t2 = default;
            t2 = default(float);
            if (!(v0_a < v1_b)) goto L0;
            t2 = v0_a;
            goto L1;
            L0: ;
            t2 = v1_b;
            goto L1;
            L1: ;
            return t2;
        }
    }

    public static float F_max(float v0_a, float v1_b)
    {
        unchecked
        {
            float t2 = default;
            t2 = default(float);
            if (!!(v0_a <= v1_b)) goto L0;
            t2 = v0_a;
            goto L1;
            L0: ;
            t2 = v1_b;
            goto L1;
            L1: ;
            return t2;
        }
    }

    public static float F_clamp(float v0_v, float v1_lo, float v2_hi)
    {
        unchecked
        {
            float t3 = default;
            t3 = default(float);
            if (!(v0_v < v1_lo)) goto L0;
            t3 = v1_lo;
            goto L1;
            L0: ;
            if (!!(v0_v <= v2_hi)) goto L2;
            t3 = v2_hi;
            goto L1;
            L2: ;
            t3 = v0_v;
            goto L1;
            L1: ;
            return t3;
        }
    }

    public static int F_drawcart()
    {
        unchecked
        {
            float t0 = default;
            float t1 = default;
            float t2 = default;
            float t3 = default;
            float t4 = default;
            float t5 = default;
            float t6 = default;
            float t7 = default;
            int t8 = default;
            t8 = default(int);
            B.Statement = 935;
            global::Bolt.Blitz.BodyCommands.DrawBody(B.Runtime, P.g_cartarmr, 0);
            B.Statement = 936;
            global::Bolt.Blitz.BodyCommands.DrawBody(B.Runtime, P.g_cartarmf, 0);
            B.Statement = 937;
            t0 = global::Bolt.Blitz.BodyCommands.BodyY(B.Runtime, P.g_cartback) + 8f;
            t1 = global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, P.g_cartback);
            t2 = global::Bolt.Blitz.BodyCommands.BodyY(B.Runtime, P.g_cartwheelr);
            t3 = global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, P.g_cartwheelr);
            P.F_drawspring(t3, t2, t1, t0);
            B.Statement = 938;
            t4 = global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, P.g_cartcab) - 6f;
            t5 = global::Bolt.Blitz.BodyCommands.BodyY(B.Runtime, P.g_cartcab) + 14f;
            t6 = global::Bolt.Blitz.BodyCommands.BodyY(B.Runtime, P.g_cartwheelf);
            t7 = global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, P.g_cartwheelf);
            P.F_drawspring(t7, t6, t4, t5);
            B.Statement = 939;
            global::Bolt.Blitz.BodyCommands.DrawBody(B.Runtime, P.g_cartback, 0);
            B.Statement = 940;
            global::Bolt.Blitz.BodyCommands.DrawBody(B.Runtime, P.g_cartfloor, 0);
            B.Statement = 941;
            global::Bolt.Blitz.BodyCommands.DrawBody(B.Runtime, P.g_cartcab, 0);
            B.Statement = 942;
            global::Bolt.Blitz.BodyCommands.DrawBody(B.Runtime, P.g_cartwheelr, 0);
            B.Statement = 943;
            global::Bolt.Blitz.BodyCommands.DrawBody(B.Runtime, P.g_cartwheelf, 0);
            return t8;
        }
    }

    public static int F_drawspring(float v0_x1, float v1_y1, float v2_x2, float v3_y2)
    {
        unchecked
        {
            float v4_dx = default;
            float v5_dy = default;
            float v6_l = default;
            int t7 = default;
            float v8_nx = default;
            float v9_ny = default;
            float v10_px = default;
            float v11_py = default;
            int v12_i = default;
            float v13_t = default;
            float v14_s = default;
            float v15_qx = default;
            float v16_qy = default;
            v4_dx = default(float);
            v5_dy = default(float);
            v6_l = default(float);
            t7 = default(int);
            v8_nx = default(float);
            v9_ny = default(float);
            v10_px = default(float);
            v11_py = default(float);
            v12_i = default(int);
            v13_t = default(float);
            v14_s = default(float);
            v15_qx = default(float);
            v16_qy = default(float);
            v4_dx = v2_x2 - v0_x1;
            v5_dy = v3_y2 - v1_y1;
            B.Statement = 946;
            v6_l = global::Bolt.Blitz.MathCommands.Sqr(v4_dx * v4_dx + v5_dy * v5_dy);
            if (!(v6_l < 1f)) goto L0;
            t7 = default(int);
            goto L1;
            L0: ;
            v8_nx = -v5_dy / v6_l * 6f;
            v9_ny = v4_dx / v6_l * 6f;
            v10_px = v0_x1;
            v11_py = v1_y1;
            if (!(P.g_lvlnight != 0)) goto L2;
            B.Statement = 954;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 110, 110, 130);
            goto L3;
            L2: ;
            B.Statement = 955;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 70, 70, 80);
            L3: ;
            v12_i = 1;
            goto L4;
            L5: ;
            v13_t = (float)v12_i / 9f;
            v14_s = 0f;
            if (!(v12_i < 9)) goto L6;
            B.Statement = 960;
            v14_s = (float)(B.Modulo(v12_i, 2) * 2 - 1);
            L6: ;
            v15_qx = v0_x1 + v4_dx * v13_t + v8_nx * v14_s;
            v16_qy = v1_y1 + v5_dy * v13_t + v9_ny * v14_s;
            B.Statement = 963;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt(v10_px), global::Bolt.Blitz.BlitzConvert.ToInt(v11_py), global::Bolt.Blitz.BlitzConvert.ToInt(v15_qx), global::Bolt.Blitz.BlitzConvert.ToInt(v16_qy));
            B.Statement = 964;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt(v10_px + 1f), global::Bolt.Blitz.BlitzConvert.ToInt(v11_py), global::Bolt.Blitz.BlitzConvert.ToInt(v15_qx + 1f), global::Bolt.Blitz.BlitzConvert.ToInt(v16_qy));
            v10_px = v15_qx;
            v11_py = v16_qy;
            v12_i = v12_i + 1;
            L4: ;
            if (!(v12_i > 9)) goto L5;
            L1: ;
            return t7;
        }
    }

    public static int F_beginground(float v0_x, float v1_y)
    {
        unchecked
        {
            int t2 = default;
            t2 = default(int);
            P.g_gn = 0;
            P.g_bx = v0_x;
            P.g_by = v1_y;
            P.g_bmaxy = v1_y;
            B.Statement = 972;
            P.F_addpoint(v0_x - 900f, v1_y);
            B.Statement = 973;
            P.F_addpoint(v0_x, v1_y);
            return t2;
        }
    }

    public static int F_addpoint(float v0_x, float v1_y)
    {
        unchecked
        {
            int t2 = default;
            t2 = default(int);
            if (!(P.g_gn >= 1500)) goto L0;
            B.Statement = 975;
            global::Bolt.Blitz.SystemCommands.RuntimeError(B.Runtime, "Too many ground points");
            L0: ;
            if (!(P.g_gn > 0)) goto L1;
            B.Statement = 977;
            if (!(v0_x <= P.a_gx[P.g_gn - 1])) goto L2;
            B.Statement = 978;
            v0_x = P.a_gx[P.g_gn - 1] + 1f;
            L2: ;
            L1: ;
            B.Statement = 979;
            P.a_gx[P.g_gn] = v0_x;
            B.Statement = 980;
            P.a_gy[P.g_gn] = v1_y;
            P.g_gn = P.g_gn + 1;
            P.g_bx = v0_x;
            P.g_by = v1_y;
            return t2;
        }
    }

    public static int F_addflat(float v0_len)
    {
        unchecked
        {
            int v1_n = default;
            float v2_x0 = default;
            int v3_i = default;
            int t4 = default;
            v1_n = default(int);
            v2_x0 = default(float);
            v3_i = default(int);
            t4 = default(int);
            B.Statement = 984;
            v1_n = global::Bolt.Blitz.BlitzConvert.ToInt(global::Bolt.Blitz.MathCommands.Ceil(v0_len / 80f));
            v2_x0 = P.g_bx;
            v3_i = 1;
            goto L0;
            L1: ;
            B.Statement = 987;
            P.F_addpoint(v2_x0 + v0_len * (float)v3_i / (float)v1_n, P.g_by);
            v3_i = v3_i + 1;
            L0: ;
            if (!(v3_i > v1_n)) goto L1;
            B.Statement = 989;
            P.F_notey(P.g_by);
            return t4;
        }
    }

    public static int F_addslope(float v0_len, float v1_dy)
    {
        unchecked
        {
            int v2_n = default;
            float v3_x0 = default;
            float v4_y0 = default;
            int v5_i = default;
            float v6_t = default;
            float v7_e = default;
            int t8 = default;
            v2_n = default(int);
            v3_x0 = default(float);
            v4_y0 = default(float);
            v5_i = default(int);
            v6_t = default(float);
            v7_e = default(float);
            t8 = default(int);
            B.Statement = 990;
            v2_n = global::Bolt.Blitz.BlitzConvert.ToInt(global::Bolt.Blitz.MathCommands.Ceil(v0_len / 60f));
            v3_x0 = P.g_bx;
            v4_y0 = P.g_by;
            v5_i = 1;
            goto L0;
            L1: ;
            v6_t = (float)v5_i / (float)v2_n;
            v7_e = v6_t * v6_t * (3f - 2f * v6_t);
            B.Statement = 996;
            P.F_addpoint(v3_x0 + v0_len * v6_t, v4_y0 + v1_dy * v7_e);
            B.Statement = 997;
            P.F_notey(P.g_by);
            v5_i = v5_i + 1;
            L0: ;
            if (!(v5_i > v2_n)) goto L1;
            return t8;
        }
    }

    public static int F_addhills(float v0_len, float v1_height, float v2_wave)
    {
        unchecked
        {
            int v3_n = default;
            float v4_x0 = default;
            float v5_y0 = default;
            int v6_waves = default;
            int v7_i = default;
            float v8_t = default;
            float t9 = default;
            float v10_y = default;
            int t11 = default;
            v3_n = default(int);
            v4_x0 = default(float);
            v5_y0 = default(float);
            v6_waves = default(int);
            v7_i = default(int);
            v8_t = default(float);
            v10_y = default(float);
            t11 = default(int);
            B.Statement = 999;
            v3_n = global::Bolt.Blitz.BlitzConvert.ToInt(global::Bolt.Blitz.MathCommands.Ceil(v0_len / 32f));
            v4_x0 = P.g_bx;
            v5_y0 = P.g_by;
            B.Statement = 1002;
            v6_waves = global::Bolt.Blitz.BlitzConvert.ToInt(P.F_max(1f, global::Bolt.Blitz.MathCommands.Floor(v0_len / v2_wave + 0.5f)));
            v7_i = 1;
            goto L0;
            L1: ;
            v8_t = (float)v7_i / (float)v3_n;
            B.Statement = 1005;
            v10_y = P.Seq(t9 = (1f - global::Bolt.Blitz.MathCommands.Cos(v8_t * (float)v6_waves * 360f)) * 0.5f * -v1_height, v5_y0 + t9);
            B.Statement = 1006;
            P.F_addpoint(v4_x0 + v0_len * v8_t, v10_y);
            B.Statement = 1007;
            P.F_notey(v10_y);
            v7_i = v7_i + 1;
            L0: ;
            if (!(v7_i > v3_n)) goto L1;
            P.g_by = v5_y0;
            return t11;
        }
    }

    public static int F_addjump(float v0_len, float v1_rise, float v2_gap, float v3_drop, float v4_land)
    {
        unchecked
        {
            int v5_n = default;
            float v6_x0 = default;
            float v7_y0 = default;
            int v8_i = default;
            float v9_t = default;
            float v10_lip = default;
            float v11_landy = default;
            int t12 = default;
            v5_n = default(int);
            v6_x0 = default(float);
            v7_y0 = default(float);
            v8_i = default(int);
            v9_t = default(float);
            v10_lip = default(float);
            v11_landy = default(float);
            t12 = default(int);
            B.Statement = 1010;
            v5_n = global::Bolt.Blitz.BlitzConvert.ToInt(global::Bolt.Blitz.MathCommands.Ceil(v0_len / 30f));
            v6_x0 = P.g_bx;
            v7_y0 = P.g_by;
            if (!(P.g_zonen < 64)) goto L0;
            B.Statement = 1014;
            P.a_zonex0[P.g_zonen] = v6_x0 - 500f;
            B.Statement = 1015;
            P.a_zonex1[P.g_zonen] = v6_x0 + v0_len + v2_gap;
            B.Statement = 1016;
            P.a_zonespeed[P.g_zonen] = 2000f;
            B.Statement = 1017;
            P.a_zoneboost[P.g_zonen] = 1;
            P.g_zonen = P.g_zonen + 1;
            L0: ;
            v8_i = 1;
            goto L1;
            L2: ;
            v9_t = (float)v8_i / (float)v5_n;
            B.Statement = 1021;
            P.F_addpoint(v6_x0 + v0_len * v9_t, v7_y0 - v1_rise * v9_t * v9_t);
            v8_i = v8_i + 1;
            L1: ;
            if (!(v8_i > v5_n)) goto L2;
            v10_lip = P.g_by;
            B.Statement = 1024;
            P.F_addpoint(P.g_bx + 6f, v10_lip + 700f);
            B.Statement = 1025;
            P.F_addpoint(P.g_bx + v2_gap - 12f, v10_lip + 700f);
            v11_landy = v10_lip + v3_drop;
            B.Statement = 1027;
            P.F_addpoint(P.g_bx + 6f, v11_landy);
            B.Statement = 1028;
            P.F_addslope(v4_land, v1_rise * 0.6f);
            B.Statement = 1029;
            P.F_notey(P.g_by);
            return t12;
        }
    }

    public static int F_addbridge(float v0_gap, float v1_sag, int v2_night)
    {
        unchecked
        {
            float v3_y0 = default;
            float v4_x0 = default;
            int v5_n = default;
            int v6_prev = default;
            float v7_px = default;
            float v8_py = default;
            int v9_i = default;
            float v10_qx = default;
            float t11 = default;
            float t12 = default;
            float v13_qy = default;
            int v14_img = default;
            int v15_b = default;
            float t16 = default;
            int t17 = default;
            T_prop v18_p = default;
            int t19 = default;
            v3_y0 = default(float);
            v4_x0 = default(float);
            v5_n = default(int);
            v6_prev = default(int);
            v7_px = default(float);
            v8_py = default(float);
            v9_i = default(int);
            v10_qx = default(float);
            v13_qy = default(float);
            v14_img = default(int);
            v15_b = default(int);
            v18_p = default(T_prop);
            t19 = default(int);
            v3_y0 = P.g_by;
            v4_x0 = P.g_bx;
            B.Statement = 1032;
            P.F_addpoint(v4_x0 + 4f, v3_y0 + 700f);
            B.Statement = 1033;
            P.F_addpoint(v4_x0 + v0_gap - 4f, v3_y0 + 700f);
            B.Statement = 1034;
            P.F_addpoint(v4_x0 + v0_gap, v3_y0);
            B.Statement = 1035;
            v5_n = global::Bolt.Blitz.BlitzConvert.ToInt(global::Bolt.Blitz.MathCommands.Ceil(v0_gap / 46f));
            v6_prev = 0;
            v7_px = v4_x0;
            v8_py = v3_y0;
            v9_i = 1;
            goto L0;
            L1: ;
            v10_qx = v4_x0 + v0_gap * (float)v9_i / (float)v5_n;
            B.Statement = 1041;
            v13_qy = P.Seq(t12 = P.Seq(t11 = global::Bolt.Blitz.MathCommands.Sin(180f * (float)v9_i / (float)v5_n), v1_sag * t11), v3_y0 + t12) + 4f;
            if (!(v9_i == v5_n)) goto L2;
            v13_qy = v3_y0 + 4f;
            L2: ;
            v14_img = P.g_imgplank;
            if (!(v2_night != 0)) goto L3;
            v14_img = P.g_imgplankn;
            L3: ;
            B.Statement = 1047;
            v15_b = global::Bolt.Blitz.BodyCommands.CreateBody(B.Runtime, v14_img, 0.45f, 3);
            B.Statement = 1048;
            global::Bolt.Blitz.BodyCommands.PositionBody(B.Runtime, v15_b, (v7_px + v10_qx) / 2f, (v8_py + v13_qy) / 2f);
            B.Statement = 1049;
            t16 = global::Bolt.Blitz.MathCommands.ATan2(v13_qy - v8_py, v10_qx - v7_px);
            t17 = v15_b;
            global::Bolt.Blitz.BodyCommands.RotateBody(B.Runtime, t17, t16);
            B.Statement = 1050;
            global::Bolt.Blitz.BodyCommands.BodyFriction(B.Runtime, v15_b, 1f);
            if (!(v9_i == 1)) goto L4;
            B.Statement = 1052;
            global::Bolt.Blitz.BodyCommands.CreateBodyPin(B.Runtime, v15_b, 0, v7_px, v8_py + 0f);
            goto L5;
            L4: ;
            B.Statement = 1053;
            global::Bolt.Blitz.BodyCommands.CreateBodyPin(B.Runtime, v15_b, v6_prev, v7_px, v8_py);
            L5: ;
            if (!(v9_i == v5_n)) goto L6;
            B.Statement = 1055;
            global::Bolt.Blitz.BodyCommands.CreateBodyPin(B.Runtime, v15_b, 0, v10_qx, v13_qy);
            L6: ;
            B.Statement = 1056;
            v18_p = B.NewObject<T_prop>(P.l_prop, new T_prop());
            B.Statement = 1057;
            B.Live<T_prop>(v18_p).f_body = v15_b;
            B.Statement = 1058;
            B.Live<T_prop>(v18_p).f_img = v14_img;
            B.Statement = 1059;
            B.Live<T_prop>(v18_p).f_kind = 1;
            v6_prev = v15_b;
            v7_px = v10_qx;
            v8_py = v13_qy;
            v9_i = v9_i + 1;
            L0: ;
            if (!(v9_i > v5_n)) goto L1;
            B.Statement = 1064;
            P.F_notey(v3_y0);
            return t19;
        }
    }

    public static int F_addseesaw(int v0_night)
    {
        unchecked
        {
            float v1_lim = default;
            float v2_y0 = default;
            float v3_x0 = default;
            float v4_cx = default;
            float t5 = default;
            float v6_cy = default;
            int v7_img = default;
            int v8_b = default;
            int v9_j = default;
            T_prop v10_p = default;
            int t11 = default;
            v1_lim = default(float);
            v2_y0 = default(float);
            v3_x0 = default(float);
            v4_cx = default(float);
            v6_cy = default(float);
            v7_img = default(int);
            v8_b = default(int);
            v9_j = default(int);
            v10_p = default(T_prop);
            t11 = default(int);
            v1_lim = 15f;
            v2_y0 = P.g_by;
            v3_x0 = P.g_bx;
            B.Statement = 1068;
            P.F_addpoint(v3_x0 + 30f, v2_y0 + 30f);
            B.Statement = 1069;
            P.F_addpoint(v3_x0 + 360f, v2_y0 + 30f);
            B.Statement = 1070;
            P.F_addpoint(v3_x0 + 390f, v2_y0);
            v4_cx = v3_x0 + 195f;
            B.Statement = 1072;
            v6_cy = P.Seq(t5 = 180f * global::Bolt.Blitz.MathCommands.Sin(v1_lim), v2_y0 - t5) - 3f;
            v7_img = P.g_imgseesaw;
            if (!(v0_night != 0)) goto L0;
            v7_img = P.g_imgseesawn;
            L0: ;
            B.Statement = 1076;
            v8_b = global::Bolt.Blitz.BodyCommands.CreateBody(B.Runtime, v7_img, 2.5f, 3);
            B.Statement = 1077;
            global::Bolt.Blitz.BodyCommands.PositionBody(B.Runtime, v8_b, v4_cx, v6_cy);
            B.Statement = 1078;
            v9_j = global::Bolt.Blitz.BodyCommands.CreateBodyPin(B.Runtime, v8_b, 0, v4_cx, v6_cy);
            B.Statement = 1079;
            global::Bolt.Blitz.BodyCommands.BodyJointLimits(B.Runtime, v9_j, -v1_lim, v1_lim);
            B.Statement = 1080;
            global::Bolt.Blitz.BodyCommands.RotateBody(B.Runtime, v8_b, -v1_lim + 1f);
            B.Statement = 1081;
            global::Bolt.Blitz.BodyCommands.BodyFriction(B.Runtime, v8_b, 1f);
            B.Statement = 1082;
            v10_p = B.NewObject<T_prop>(P.l_prop, new T_prop());
            B.Statement = 1083;
            B.Live<T_prop>(v10_p).f_body = v8_b;
            B.Statement = 1084;
            B.Live<T_prop>(v10_p).f_img = v7_img;
            B.Statement = 1085;
            B.Live<T_prop>(v10_p).f_kind = 2;
            B.Statement = 1086;
            B.Live<T_prop>(v10_p).f_x = v4_cx;
            B.Statement = 1087;
            B.Live<T_prop>(v10_p).f_y = v6_cy;
            B.Statement = 1088;
            P.F_notey(v2_y0);
            return t11;
        }
    }

    public static int F_addlogs(int v0_count, float v1_aheadx, float v2_triggerback)
    {
        unchecked
        {
            T_logdrop v3_d = default;
            float t4 = default;
            int t5 = default;
            v3_d = default(T_logdrop);
            t5 = default(int);
            B.Statement = 1089;
            v3_d = B.NewObject<T_logdrop>(P.l_logdrop, new T_logdrop());
            B.Statement = 1090;
            B.Live<T_logdrop>(v3_d).f_x = P.g_bx + v1_aheadx;
            B.Statement = 1091;
            t4 = B.Live<T_logdrop>(v3_d).f_x - v2_triggerback;
            B.Live<T_logdrop>(v3_d).f_triggerx = t4;
            B.Statement = 1092;
            B.Live<T_logdrop>(v3_d).f_count = v0_count;
            B.Statement = 1093;
            B.Live<T_logdrop>(v3_d).f_y = -1f;
            return t5;
        }
    }

    public static int F_addlyinglogs(int v0_count, float v1_spacing, int v2_night)
    {
        unchecked
        {
            int v3_i = default;
            int t4 = default;
            v3_i = default(int);
            t4 = default(int);
            v3_i = 0;
            goto L0;
            L1: ;
            B.Statement = 1095;
            P.F_makelog(P.g_bx + 40f + (float)v3_i * v1_spacing, -1f, v2_night, 0f);
            v3_i = v3_i + 1;
            L0: ;
            if (!(v3_i > v0_count - 1)) goto L1;
            return t4;
        }
    }

    public static int F_makelog(float v0_x, float v1_y, int v2_night, float v3_speed)
    {
        unchecked
        {
            int v4_img = default;
            int v5_b = default;
            T_prop v6_p = default;
            int t7 = default;
            v4_img = default(int);
            v5_b = default(int);
            v6_p = default(T_prop);
            t7 = default(int);
            if (!(v1_y < 0f)) goto L0;
            B.Statement = 1098;
            v1_y = P.F_groundyat(v0_x) - 12f;
            L0: ;
            v4_img = P.g_imglog;
            if (!(v2_night != 0)) goto L1;
            v4_img = P.g_imglogn;
            L1: ;
            B.Statement = 1102;
            v5_b = global::Bolt.Blitz.BodyCommands.CreateBody(B.Runtime, v4_img, 0.35f, 1);
            B.Statement = 1103;
            global::Bolt.Blitz.BodyCommands.PositionBody(B.Runtime, v5_b, v0_x, v1_y);
            B.Statement = 1104;
            global::Bolt.Blitz.BodyCommands.BodyFriction(B.Runtime, v5_b, 0.9f);
            if (!B.FloatNotEqual(v3_speed, 0f)) goto L2;
            B.Statement = 1106;
            global::Bolt.Blitz.BodyCommands.BodyVelocity(B.Runtime, v5_b, v3_speed, 0f);
            B.Statement = 1107;
            global::Bolt.Blitz.BodyCommands.SpinBody(B.Runtime, v5_b, v3_speed / 10f * 180f / 3.1415927f);
            L2: ;
            B.Statement = 1108;
            v6_p = B.NewObject<T_prop>(P.l_prop, new T_prop());
            B.Statement = 1109;
            B.Live<T_prop>(v6_p).f_body = v5_b;
            B.Statement = 1110;
            B.Live<T_prop>(v6_p).f_img = v4_img;
            B.Statement = 1111;
            B.Live<T_prop>(v6_p).f_kind = 3;
            return t7;
        }
    }

    public static int F_addboxprop(float v0_dx, int v1_night)
    {
        unchecked
        {
            int v2_img = default;
            int v3_b = default;
            float t4 = default;
            float t5 = default;
            int t6 = default;
            float t7 = default;
            T_prop v8_p = default;
            int t9 = default;
            v2_img = default(int);
            v3_b = default(int);
            v8_p = default(T_prop);
            t9 = default(int);
            v2_img = P.g_imgcrate;
            if (!(v1_night != 0)) goto L0;
            v2_img = P.g_imgcraten;
            L0: ;
            B.Statement = 1115;
            v3_b = global::Bolt.Blitz.BodyCommands.CreateBody(B.Runtime, v2_img, 0.6f, 3);
            B.Statement = 1116;
            t4 = P.g_bx + v0_dx;
            t5 = B.At(P.F_groundyat(P.g_bx + v0_dx), 1116) - 16f;
            t6 = v3_b;
            global::Bolt.Blitz.BodyCommands.PositionBody(B.Runtime, t6, t4, t5);
            B.Statement = 1117;
            v8_p = B.NewObject<T_prop>(P.l_prop, new T_prop());
            B.Statement = 1118;
            B.Live<T_prop>(v8_p).f_body = v3_b;
            B.Statement = 1119;
            B.Live<T_prop>(v8_p).f_img = v2_img;
            B.Statement = 1120;
            B.Live<T_prop>(v8_p).f_kind = 4;
            return t9;
        }
    }

    public static int F_addcoins(float v0_dx, int v1_count, float v2_spacing, float v3_h)
    {
        unchecked
        {
            int v4_i = default;
            T_coin v5_c = default;
            int t6 = default;
            v4_i = default(int);
            v5_c = default(T_coin);
            t6 = default(int);
            v4_i = 0;
            goto L0;
            L1: ;
            B.Statement = 1122;
            v5_c = B.NewObject<T_coin>(P.l_coin, new T_coin());
            B.Statement = 1123;
            B.Live<T_coin>(v5_c).f_x = P.g_bx + v0_dx + (float)v4_i * v2_spacing;
            B.Statement = 1124;
            B.Live<T_coin>(v5_c).f_y = -v3_h;
            v4_i = v4_i + 1;
            L0: ;
            if (!(v4_i > v1_count - 1)) goto L1;
            return t6;
        }
    }

    public static int F_addcoinarc(float v0_dx, int v1_count, float v2_len, float v3_h)
    {
        unchecked
        {
            float v4_gy = default;
            int v5_i = default;
            T_coin v6_c = default;
            float t7 = default;
            float v8_t = default;
            int t9 = default;
            v4_gy = default(float);
            v5_i = default(int);
            v6_c = default(T_coin);
            v8_t = default(float);
            t9 = default(int);
            v4_gy = P.g_by;
            v5_i = 0;
            goto L0;
            L1: ;
            B.Statement = 1128;
            v6_c = B.NewObject<T_coin>(P.l_coin, new T_coin());
            B.Statement = 1129;
            v8_t = P.Seq(t7 = P.F_max(1f, (float)(v1_count - 1)), (float)v5_i / t7);
            B.Statement = 1130;
            B.Live<T_coin>(v6_c).f_x = P.g_bx + v0_dx + v2_len * v8_t;
            B.Statement = 1131;
            B.Live<T_coin>(v6_c).f_y = v4_gy - 60f - v3_h * 4f * v8_t * (1f - v8_t);
            v5_i = v5_i + 1;
            L0: ;
            if (!(v5_i > v1_count - 1)) goto L1;
            return t9;
        }
    }

    public static int F_notey(float v0_y)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            if (!!(v0_y <= P.g_bmaxy)) goto L0;
            P.g_bmaxy = v0_y;
            L0: ;
            return t1;
        }
    }

    public static int F_addfinish()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            P.g_lvlfinishx = P.g_bx + 120f;
            B.Statement = 1136;
            P.F_addflat(1000f);
            return t0;
        }
    }

    public static int F_finishground(int v0_night)
    {
        unchecked
        {
            int v1_i = default;
            float t2 = default;
            float t3 = default;
            float t4 = default;
            float t5 = default;
            int t6 = default;
            float t7 = default;
            float t8 = default;
            float t9 = default;
            float t10 = default;
            float t11 = default;
            float t12 = default;
            float t13 = default;
            float t14 = default;
            T_coin v15_c = default;
            float t16 = default;
            float t17 = default;
            T_coin t18 = default;
            float v19_x = default;
            float v20_gy = default;
            float v21_steep = default;
            T_deco v22_d = default;
            float t23 = default;
            int t24 = default;
            v1_i = default(int);
            v15_c = default(T_coin);
            v19_x = default(float);
            v20_gy = default(float);
            v21_steep = default(float);
            v22_d = default(T_deco);
            t24 = default(int);
            v1_i = 0;
            goto L0;
            L1: ;
            B.Statement = 1138;
            t6 = P.Seq(P.Seq(P.Seq(P.Seq(t2 = P.a_gx[v1_i + 1], t3 = P.a_gy[v1_i + 1]), t4 = P.a_gy[v1_i]), t5 = P.a_gx[v1_i]), global::Bolt.Blitz.BodyCommands.CreateLineBody(B.Runtime, t5, t4, t2, t3));
            P.a_gline[v1_i] = t6;
            B.Statement = 1139;
            global::Bolt.Blitz.BodyCommands.BodyFriction(B.Runtime, P.a_gline[v1_i], 1f);
            v1_i = v1_i + 1;
            L0: ;
            if (!(v1_i > P.g_gn - 2)) goto L1;
            B.Statement = 1141;
            P.a_gline[P.g_gn - 1] = 0;
            B.Statement = 1142;
            P.g_walll = P.Seq(P.Seq(P.Seq(P.Seq(t7 = P.a_gx[0] + 40f, t8 = P.a_gy[0] - 2000f), t9 = P.a_gy[0]), t10 = P.a_gx[0] + 40f), global::Bolt.Blitz.BodyCommands.CreateLineBody(B.Runtime, t10, t9, t7, t8));
            B.Statement = 1143;
            P.g_wallr = P.Seq(P.Seq(P.Seq(P.Seq(t11 = P.a_gx[P.g_gn - 1] - 40f, t12 = P.a_gy[P.g_gn - 1] - 2000f), t13 = P.a_gy[P.g_gn - 1]), t14 = P.a_gx[P.g_gn - 1] - 40f), global::Bolt.Blitz.BodyCommands.CreateLineBody(B.Runtime, t14, t13, t11, t12));
            B.Statement = 1144;
            P.g_lvllength = P.a_gx[P.g_gn - 1];
            P.g_lvlkilly = P.g_bmaxy + 320f;
            B.Statement = 1146;
            t18 = B.First<T_coin>(P.l_coin);
            v15_c = t18;
            if ((object)t18 == null) goto L2;
            L3: ;
            B.Statement = 1147;
            if (!(((B.Live<T_coin>(v15_c).f_y < 0f ? 1 : 0) & (!(B.Live<T_coin>(v15_c).f_y <= -1000f) ? 1 : 0)) != 0)) goto L4;
            B.Statement = 1148;
            t16 = B.At(P.F_groundyat(B.Live<T_coin>(v15_c).f_x), 1148) + B.Live<T_coin>(v15_c).f_y;
            B.Live<T_coin>(v15_c).f_y = t16;
            L4: ;
            B.Statement = 1149;
            t18 = B.EachNext<T_coin>(v15_c);
            v15_c = t18;
            if ((object)t18 != null) goto L3;
            L2: ;
            B.Statement = 1150;
            global::Bolt.Blitz.MathCommands.SeedRnd(B.Runtime, P.g_bseed);
            B.Statement = 1151;
            v19_x = P.a_gx[0] + 300f;
            goto L5;
            L6: ;
            B.Statement = 1153;
            v20_gy = P.F_groundyat(v19_x);
            B.Statement = 1154;
            v21_steep = B.Abs(B.At(P.F_groundyat(v19_x + 40f), 1154) - P.F_groundyat(v19_x - 40f));
            if (!(((v20_gy < P.g_bmaxy + 10f ? 1 : 0) & (v21_steep < 30f ? 1 : 0) & (!(B.Abs(v19_x - P.g_lvlfinishx) <= 160f) ? 1 : 0)) != 0)) goto L7;
            B.Statement = 1156;
            v22_d = B.NewObject<T_deco>(P.l_deco, new T_deco());
            B.Statement = 1157;
            B.Live<T_deco>(v22_d).f_x = v19_x;
            B.Statement = 1158;
            B.Live<T_deco>(v22_d).f_y = v20_gy + 8f;
            B.Statement = 1159;
            if (!(global::Bolt.Blitz.MathCommands.Rand(B.Runtime, 0, 2) == 0)) goto L8;
            B.Statement = 1160;
            B.Live<T_deco>(v22_d).f_img = P.g_imgtree;
            B.Statement = 1161;
            B.Live<T_deco>(v22_d).f_layer = 0;
            goto L9;
            L8: ;
            B.Statement = 1162;
            B.Live<T_deco>(v22_d).f_img = P.g_imgbush;
            B.Statement = 1163;
            B.Live<T_deco>(v22_d).f_layer = 1;
            L9: ;
            L7: ;
            B.Statement = 1164;
            v19_x = P.Seq(t23 = (float)global::Bolt.Blitz.MathCommands.Rand(B.Runtime, 160, 520), v19_x + t23);
            L5: ;
            if (v19_x < P.g_lvllength - 200f) goto L6;
            return t24;
        }
    }

    public static int F_clearworld()
    {
        unchecked
        {
            T_prop v0_p = default;
            T_prop t1 = default;
            T_coin v2_c = default;
            T_coin t3 = default;
            T_deco v4_d = default;
            T_deco t5 = default;
            T_logdrop v6_l = default;
            T_logdrop t7 = default;
            T_spark v8_s = default;
            T_spark t9 = default;
            int t10 = default;
            v0_p = default(T_prop);
            v2_c = default(T_coin);
            v4_d = default(T_deco);
            v6_l = default(T_logdrop);
            v8_s = default(T_spark);
            t10 = default(int);
            B.Statement = 1166;
            t1 = B.First<T_prop>(P.l_prop);
            v0_p = t1;
            if ((object)t1 == null) goto L0;
            L1: ;
            B.Statement = 1167;
            B.Delete(v0_p);
            B.Statement = 1168;
            t1 = B.EachNext<T_prop>(v0_p);
            v0_p = t1;
            if ((object)t1 != null) goto L1;
            L0: ;
            B.Statement = 1169;
            t3 = B.First<T_coin>(P.l_coin);
            v2_c = t3;
            if ((object)t3 == null) goto L2;
            L3: ;
            B.Statement = 1170;
            B.Delete(v2_c);
            B.Statement = 1171;
            t3 = B.EachNext<T_coin>(v2_c);
            v2_c = t3;
            if ((object)t3 != null) goto L3;
            L2: ;
            B.Statement = 1172;
            t5 = B.First<T_deco>(P.l_deco);
            v4_d = t5;
            if ((object)t5 == null) goto L4;
            L5: ;
            B.Statement = 1173;
            B.Delete(v4_d);
            B.Statement = 1174;
            t5 = B.EachNext<T_deco>(v4_d);
            v4_d = t5;
            if ((object)t5 != null) goto L5;
            L4: ;
            B.Statement = 1175;
            t7 = B.First<T_logdrop>(P.l_logdrop);
            v6_l = t7;
            if ((object)t7 == null) goto L6;
            L7: ;
            B.Statement = 1176;
            B.Delete(v6_l);
            B.Statement = 1177;
            t7 = B.EachNext<T_logdrop>(v6_l);
            v6_l = t7;
            if ((object)t7 != null) goto L7;
            L6: ;
            B.Statement = 1178;
            t9 = B.First<T_spark>(P.l_spark);
            v8_s = t9;
            if ((object)t9 == null) goto L8;
            L9: ;
            B.Statement = 1179;
            B.Delete(v8_s);
            B.Statement = 1180;
            t9 = B.EachNext<T_spark>(v8_s);
            v8_s = t9;
            if ((object)t9 != null) goto L9;
            L8: ;
            P.g_gn = 0;
            P.g_gcursor = 0;
            return t10;
        }
    }

    public static float F_groundyat(float v0_x)
    {
        unchecked
        {
            float t1 = default;
            int t2 = default;
            int t3 = default;
            float v4_x0 = default;
            float v5_x1 = default;
            float v6_t = default;
            float t7 = default;
            t1 = default(float);
            v4_x0 = default(float);
            v5_x1 = default(float);
            v6_t = default(float);
            if (!(P.g_gn < 2)) goto L0;
            t1 = 0f;
            goto L1;
            L0: ;
            B.Statement = 1185;
            if (!(v0_x <= P.a_gx[0])) goto L2;
            B.Statement = 1186;
            t1 = P.a_gy[0];
            goto L1;
            L2: ;
            B.Statement = 1187;
            if (!!(v0_x < P.a_gx[P.g_gn - 1])) goto L3;
            B.Statement = 1188;
            t1 = P.a_gy[P.g_gn - 1];
            goto L1;
            L3: ;
            if (!(((P.g_gcursor < 0 ? 1 : 0) | (P.g_gcursor > P.g_gn - 2 ? 1 : 0)) != 0)) goto L4;
            P.g_gcursor = 0;
            L4: ;
            B.Statement = 1191;
            goto L5;
            L6: ;
            P.g_gcursor = P.g_gcursor - 1;
            B.Statement = 1193;
            L5: ;
            if (P.Seq(t2 = !(P.a_gx[P.g_gcursor] <= v0_x) ? 1 : 0, (P.g_gcursor > 0 ? 1 : 0) & t2) != 0) goto L6;
            B.Statement = 1194;
            goto L7;
            L8: ;
            P.g_gcursor = P.g_gcursor + 1;
            B.Statement = 1196;
            L7: ;
            if (P.Seq(t3 = P.a_gx[P.g_gcursor + 1] < v0_x ? 1 : 0, (P.g_gcursor < P.g_gn - 2 ? 1 : 0) & t3) != 0) goto L8;
            B.Statement = 1197;
            v4_x0 = P.a_gx[P.g_gcursor];
            B.Statement = 1198;
            v5_x1 = P.a_gx[P.g_gcursor + 1];
            v6_t = (v0_x - v4_x0) / (v5_x1 - v4_x0);
            B.Statement = 1200;
            t1 = P.Seq(t7 = (P.a_gy[P.g_gcursor + 1] - P.a_gy[P.g_gcursor]) * v6_t, P.a_gy[P.g_gcursor] + t7);
            goto L1;
            L1: ;
            return t1;
        }
    }

    public static int F_updatelogdrops(float v0_cartx)
    {
        unchecked
        {
            T_logdrop v1_d = default;
            int t2 = default;
            int v3_i = default;
            float t4 = default;
            int t5 = default;
            float t6 = default;
            float t7 = default;
            int t8 = default;
            T_logdrop t9 = default;
            int t10 = default;
            v1_d = default(T_logdrop);
            v3_i = default(int);
            t10 = default(int);
            B.Statement = 1201;
            t9 = B.First<T_logdrop>(P.l_logdrop);
            v1_d = t9;
            if ((object)t9 == null) goto L0;
            L1: ;
            B.Statement = 1202;
            if (!(P.Seq(t2 = !(v0_cartx <= B.Live<T_logdrop>(v1_d).f_triggerx) ? 1 : 0, (B.Live<T_logdrop>(v1_d).f_done == 0 ? 1 : 0) & t2) != 0)) goto L2;
            B.Statement = 1203;
            B.Live<T_logdrop>(v1_d).f_done = 1;
            B.Statement = 1204;
            v3_i = 0;
            goto L3;
            L4: ;
            B.Statement = 1205;
            t4 = B.At(P.F_groundyat(B.Live<T_logdrop>(v1_d).f_x + (float)(v3_i * 90)), 1205) - 30f;
            t5 = P.g_lvlnight;
            t6 = B.Live<T_logdrop>(v1_d).f_x + (float)(v3_i * 90);
            P.F_makelog(t6, t4, t5, -60f);
            B.Statement = 1206;
            v3_i = v3_i + 1;
            L3: ;
            if (!P.Seq(t8 = B.Live<T_logdrop>(v1_d).f_count - 1, v3_i > t8)) goto L4;
            L2: ;
            B.Statement = 1207;
            t9 = B.EachNext<T_logdrop>(v1_d);
            v1_d = t9;
            if ((object)t9 != null) goto L1;
            L0: ;
            return t10;
        }
    }

    public static int F_addsparks(float v0_x, float v1_y, int v2_n, int v3_r, int v4_g, int v5_b, float v6_speed)
    {
        unchecked
        {
            int v7_i = default;
            T_spark v8_s = default;
            float v9_a = default;
            float v10_v = default;
            float t11 = default;
            float t12 = default;
            float t13 = default;
            int t14 = default;
            int t15 = default;
            v7_i = default(int);
            v8_s = default(T_spark);
            v9_a = default(float);
            v10_v = default(float);
            t15 = default(int);
            v7_i = 1;
            goto L0;
            L1: ;
            B.Statement = 1209;
            v8_s = B.NewObject<T_spark>(P.l_spark, new T_spark());
            B.Statement = 1210;
            B.Live<T_spark>(v8_s).f_x = v0_x;
            B.Statement = 1211;
            B.Live<T_spark>(v8_s).f_y = v1_y;
            B.Statement = 1212;
            v9_a = global::Bolt.Blitz.MathCommands.Rnd(B.Runtime, 0f, 360f);
            B.Statement = 1213;
            v10_v = global::Bolt.Blitz.MathCommands.Rnd(B.Runtime, v6_speed * 0.3f, v6_speed);
            B.Statement = 1214;
            t11 = global::Bolt.Blitz.MathCommands.Cos(v9_a) * v10_v;
            B.Live<T_spark>(v8_s).f_vx = t11;
            B.Statement = 1215;
            t12 = global::Bolt.Blitz.MathCommands.Sin(v9_a) * v10_v - v6_speed * 0.4f;
            B.Live<T_spark>(v8_s).f_vy = t12;
            B.Statement = 1216;
            t13 = global::Bolt.Blitz.MathCommands.Rnd(B.Runtime, 0.5f, 1.1f);
            B.Live<T_spark>(v8_s).f_life = t13;
            B.Statement = 1217;
            B.Live<T_spark>(v8_s).f_r = v3_r;
            B.Statement = 1218;
            B.Live<T_spark>(v8_s).f_g = v4_g;
            B.Statement = 1219;
            B.Live<T_spark>(v8_s).f_b = v5_b;
            B.Statement = 1220;
            t14 = global::Bolt.Blitz.MathCommands.Rand(B.Runtime, 2, 4);
            B.Live<T_spark>(v8_s).f_size = t14;
            v7_i = v7_i + 1;
            L0: ;
            if (!(v7_i > v2_n)) goto L1;
            return t15;
        }
    }

    public static int F_updatesparks(float v0_dt)
    {
        unchecked
        {
            T_spark v1_s = default;
            float t2 = default;
            float t3 = default;
            float t4 = default;
            float t5 = default;
            float t6 = default;
            float t7 = default;
            float t8 = default;
            T_spark t9 = default;
            int t10 = default;
            v1_s = default(T_spark);
            t10 = default(int);
            B.Statement = 1222;
            t9 = B.First<T_spark>(P.l_spark);
            v1_s = t9;
            if ((object)t9 == null) goto L0;
            L1: ;
            B.Statement = 1223;
            t3 = P.Seq(t2 = 720f * v0_dt, B.Live<T_spark>(v1_s).f_vy + t2);
            B.Live<T_spark>(v1_s).f_vy = t3;
            B.Statement = 1224;
            t5 = P.Seq(t4 = B.Live<T_spark>(v1_s).f_vx * v0_dt, B.Live<T_spark>(v1_s).f_x + t4);
            B.Live<T_spark>(v1_s).f_x = t5;
            B.Statement = 1225;
            t7 = P.Seq(t6 = B.Live<T_spark>(v1_s).f_vy * v0_dt, B.Live<T_spark>(v1_s).f_y + t6);
            B.Live<T_spark>(v1_s).f_y = t7;
            B.Statement = 1226;
            t8 = B.Live<T_spark>(v1_s).f_life - v0_dt;
            B.Live<T_spark>(v1_s).f_life = t8;
            B.Statement = 1227;
            if (!(B.Live<T_spark>(v1_s).f_life <= 0f)) goto L2;
            B.Statement = 1228;
            B.Delete(v1_s);
            L2: ;
            B.Statement = 1229;
            t9 = B.EachNext<T_spark>(v1_s);
            v1_s = t9;
            if ((object)t9 != null) goto L1;
            L0: ;
            return t10;
        }
    }

    public static int F_drawsparks()
    {
        unchecked
        {
            T_spark v0_s = default;
            int t1 = default;
            int t2 = default;
            int t3 = default;
            int t4 = default;
            int t5 = default;
            int t6 = default;
            int t7 = default;
            T_spark t8 = default;
            int t9 = default;
            v0_s = default(T_spark);
            t9 = default(int);
            B.Statement = 1230;
            t8 = B.First<T_spark>(P.l_spark);
            v0_s = t8;
            if ((object)t8 == null) goto L0;
            L1: ;
            B.Statement = 1231;
            t1 = B.Live<T_spark>(v0_s).f_g;
            t2 = B.Live<T_spark>(v0_s).f_b;
            t3 = B.Live<T_spark>(v0_s).f_r;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, t3, t1, t2);
            B.Statement = 1232;
            t4 = B.Live<T_spark>(v0_s).f_size;
            t5 = B.Live<T_spark>(v0_s).f_size;
            t6 = global::Bolt.Blitz.BlitzConvert.ToInt(B.Live<T_spark>(v0_s).f_y);
            t7 = global::Bolt.Blitz.BlitzConvert.ToInt(B.Live<T_spark>(v0_s).f_x);
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, t7, t6, t5, t4, 1);
            B.Statement = 1233;
            t8 = B.EachNext<T_spark>(v0_s);
            v0_s = t8;
            if ((object)t8 != null) goto L1;
            L0: ;
            return t9;
        }
    }

    public static int F_skytop(int v0_c)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            switch (P.g_lvlsky)
            {
                case 1: goto L0;
                case 2: goto L1;
            }
            goto L2;
            L0: ;
            B.Statement = 1235;
            t1 = P.F_pick3(v0_c, 90, 110, 190);
            goto L3;
            goto L2;
            L1: ;
            B.Statement = 1236;
            t1 = P.F_pick3(v0_c, 10, 14, 40);
            goto L3;
            goto L2;
            L2: ;
            B.Statement = 1237;
            t1 = P.F_pick3(v0_c, 100, 170, 235);
            goto L3;
            L3: ;
            return t1;
        }
    }

    public static int F_skybottom(int v0_c)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            switch (P.g_lvlsky)
            {
                case 1: goto L0;
                case 2: goto L1;
            }
            goto L2;
            L0: ;
            B.Statement = 1239;
            t1 = P.F_pick3(v0_c, 250, 180, 120);
            goto L3;
            goto L2;
            L1: ;
            B.Statement = 1240;
            t1 = P.F_pick3(v0_c, 30, 36, 80);
            goto L3;
            goto L2;
            L2: ;
            B.Statement = 1241;
            t1 = P.F_pick3(v0_c, 200, 230, 250);
            goto L3;
            L3: ;
            return t1;
        }
    }

    public static int F_pick3(int v0_c, int v1_a, int v2_b, int v3_d)
    {
        unchecked
        {
            int t4 = default;
            t4 = default(int);
            if (!(v0_c == 0)) goto L0;
            t4 = v1_a;
            goto L1;
            L0: ;
            if (!(v0_c == 1)) goto L2;
            t4 = v2_b;
            goto L1;
            L2: ;
            t4 = v3_d;
            goto L1;
            L1: ;
            return t4;
        }
    }

    public static int F_drawsky()
    {
        unchecked
        {
            int v0_bands = default;
            int v1_i = default;
            float v2_t = default;
            float t3 = default;
            float t4 = default;
            float t5 = default;
            int t6 = default;
            int t7 = default;
            int t8 = default;
            int t9 = default;
            int t10 = default;
            int t11 = default;
            int t12 = default;
            int v13_sx = default;
            int v14_c = default;
            int t15 = default;
            int t16 = default;
            int t17 = default;
            v0_bands = default(int);
            v1_i = default(int);
            v2_t = default(float);
            v13_sx = default(int);
            v14_c = default(int);
            t17 = default(int);
            v0_bands = 24;
            v1_i = 0;
            goto L0;
            L1: ;
            v2_t = (float)v1_i / (float)(v0_bands - 1);
            B.Statement = 1250;
            t6 = global::Bolt.Blitz.BlitzConvert.ToInt(P.Seq(t4 = (float)(B.At(P.F_skybottom(1), 1250) - B.At(P.F_skytop(1), 1250)) * v2_t, (float)B.At(P.F_skytop(1), 1250) + t4));
            t7 = global::Bolt.Blitz.BlitzConvert.ToInt(P.Seq(t5 = (float)(B.At(P.F_skybottom(2), 1250) - B.At(P.F_skytop(2), 1250)) * v2_t, (float)B.At(P.F_skytop(2), 1250) + t5));
            t8 = global::Bolt.Blitz.BlitzConvert.ToInt(P.Seq(t3 = (float)(B.At(P.F_skybottom(0), 1250) - B.At(P.F_skytop(0), 1250)) * v2_t, (float)B.At(P.F_skytop(0), 1250) + t3));
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, t8, t6, t7);
            B.Statement = 1251;
            t10 = B.Divide(v1_i * P.g_gh, v0_bands);
            t11 = B.Divide(P.g_gh, v0_bands) + 1;
            t12 = P.g_gw;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 0, t10, t12, t11, 1);
            v1_i = v1_i + 1;
            L0: ;
            if (!(v1_i > v0_bands - 1)) goto L1;
            if (!(P.g_lvlsky == 2)) goto L2;
            B.Statement = 1254;
            global::Bolt.Blitz.MathCommands.SeedRnd(B.Runtime, 7);
            v1_i = 1;
            goto L3;
            L4: ;
            B.Statement = 1256;
            v13_sx = global::Bolt.Blitz.BlitzConvert.ToInt(((float)global::Bolt.Blitz.MathCommands.Rand(B.Runtime, 0, 4000) - P.g_camx * 0.05f) % (float)P.g_gw);
            if (!(v13_sx < 0)) goto L5;
            v13_sx = v13_sx + P.g_gw;
            L5: ;
            B.Statement = 1259;
            v14_c = global::Bolt.Blitz.MathCommands.Rand(B.Runtime, 120, 230);
            B.Statement = 1260;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, v14_c, v14_c, v14_c + 20);
            B.Statement = 1261;
            t15 = global::Bolt.Blitz.MathCommands.Rand(B.Runtime, 0, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.6f));
            t16 = v13_sx;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, t16, t15, 2, 2, 1);
            v1_i = v1_i + 1;
            L3: ;
            if (!(v1_i > 90)) goto L4;
            L2: ;
            return t17;
        }
    }

    public static int F_drawhills()
    {
        unchecked
        {
            int v0_layer = default;
            int v1_sx = default;
            float v2_par = default;
            float v3_base = default;
            float v4_amp = default;
            int v5_r = default;
            int v6_g = default;
            int v7_b = default;
            float v8_yoff = default;
            float v9_wx = default;
            float t10 = default;
            float t11 = default;
            float v12_hy = default;
            int t13 = default;
            v0_layer = default(int);
            v1_sx = default(int);
            v2_par = default(float);
            v3_base = default(float);
            v4_amp = default(float);
            v5_r = default(int);
            v6_g = default(int);
            v7_b = default(int);
            v8_yoff = default(float);
            v9_wx = default(float);
            v12_hy = default(float);
            t13 = default(int);
            v0_layer = 0;
            goto L0;
            L1: ;
            if (!(v0_layer == 0)) goto L2;
            v2_par = 0.25f;
            v3_base = (float)P.g_gh * 0.55f;
            v4_amp = 70f;
            goto L3;
            L2: ;
            v2_par = 0.5f;
            v3_base = (float)P.g_gh * 0.68f;
            v4_amp = 55f;
            L3: ;
            switch (P.g_lvlsky)
            {
                case 2: goto L4;
                case 1: goto L5;
            }
            if (!(v0_layer == 0)) goto L6;
            v5_r = 150;
            v6_g = 190;
            v7_b = 200;
            goto L7;
            L6: ;
            v5_r = 110;
            v6_g = 175;
            v7_b = 120;
            L7: ;
            goto L8;
            L4: ;
            if (!(v0_layer == 0)) goto L9;
            v5_r = 22;
            v6_g = 30;
            v7_b = 52;
            goto L10;
            L9: ;
            v5_r = 18;
            v6_g = 36;
            v7_b = 40;
            L10: ;
            goto L8;
            L5: ;
            if (!(v0_layer == 0)) goto L11;
            v5_r = 150;
            v6_g = 120;
            v7_b = 150;
            goto L12;
            L11: ;
            v5_r = 110;
            v6_g = 130;
            v7_b = 100;
            L12: ;
            goto L8;
            L8: ;
            B.Statement = 1301;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, v5_r, v6_g, v7_b);
            v8_yoff = -(P.g_camy - P.g_lvlstarty + (float)P.g_gh * 0.5f) * v2_par * 0.3f;
            v1_sx = 0;
            goto L13;
            L14: ;
            v9_wx = P.g_camx * v2_par + (float)v1_sx + (float)(v0_layer * 1700);
            B.Statement = 1305;
            v12_hy = P.Seq(t11 = P.Seq(t10 = global::Bolt.Blitz.MathCommands.Sin(v9_wx * 0.11f) * 0.6f + global::Bolt.Blitz.MathCommands.Sin(v9_wx * 0.037f + 40f) * 0.8f + global::Bolt.Blitz.MathCommands.Sin(v9_wx * 0.23f) * 0.15f, v4_amp * t10), v3_base + v8_yoff - t11);
            if (!(v12_hy < (float)P.g_gh)) goto L15;
            B.Statement = 1307;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v1_sx, global::Bolt.Blitz.BlitzConvert.ToInt(v12_hy), 8, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh - v12_hy), 1);
            L15: ;
            v1_sx = v1_sx + 8;
            L13: ;
            if (!(v1_sx > P.g_gw)) goto L14;
            v0_layer = v0_layer + 1;
            L0: ;
            if (!(v0_layer > 1)) goto L1;
            return t13;
        }
    }

    public static int F_drawclouds()
    {
        unchecked
        {
            int t0 = default;
            int v1_i = default;
            float v2_wx = default;
            float v3_y = default;
            t0 = default(int);
            v1_i = default(int);
            v2_wx = default(float);
            v3_y = default(float);
            if (!(P.g_lvlsky == 2)) goto L0;
            t0 = default(int);
            goto L1;
            L0: ;
            v1_i = 0;
            goto L2;
            L3: ;
            v2_wx = (float)(v1_i * 700 + 200) - P.g_camx * 0.15f;
            v2_wx = v2_wx % 4900f;
            if (!(v2_wx < -250f)) goto L4;
            v2_wx = v2_wx + 4900f;
            L4: ;
            B.Statement = 1317;
            v3_y = (float)(50 + B.Modulo(v1_i * 53, 160)) - (P.g_camy - P.g_lvlstarty + (float)P.g_gh * 0.5f) * 0.05f;
            B.Statement = 1318;
            if (!(B.Modulo(v1_i, 2) != 0)) goto L5;
            B.Statement = 1319;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, P.g_imgcloud1, global::Bolt.Blitz.BlitzConvert.ToInt(v2_wx), global::Bolt.Blitz.BlitzConvert.ToInt(v3_y), 0);
            goto L6;
            L5: ;
            B.Statement = 1320;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, P.g_imgcloud2, global::Bolt.Blitz.BlitzConvert.ToInt(v2_wx), global::Bolt.Blitz.BlitzConvert.ToInt(v3_y), 0);
            L6: ;
            v1_i = v1_i + 1;
            L2: ;
            if (!(v1_i > 6)) goto L3;
            L1: ;
            return t0;
        }
    }

    public static int F_drawground()
    {
        unchecked
        {
            int v0_gr = default;
            int v1_gg = default;
            int v2_gb = default;
            int v3_dr = default;
            int v4_dg = default;
            int v5_db = default;
            int v6_er = default;
            int v7_eg = default;
            int v8_eb = default;
            int v9_sx = default;
            float v10_wx = default;
            int v11_gy = default;
            int t12 = default;
            v0_gr = default(int);
            v1_gg = default(int);
            v2_gb = default(int);
            v3_dr = default(int);
            v4_dg = default(int);
            v5_db = default(int);
            v6_er = default(int);
            v7_eg = default(int);
            v8_eb = default(int);
            v9_sx = default(int);
            v10_wx = default(float);
            v11_gy = default(int);
            t12 = default(int);
            if (!(P.g_lvlsky == 2)) goto L0;
            v0_gr = 40;
            v1_gg = 75;
            v2_gb = 50;
            v3_dr = 52;
            v4_dg = 38;
            v5_db = 34;
            v6_er = 38;
            v7_eg = 28;
            v8_eb = 26;
            goto L1;
            L0: ;
            if (!(P.g_lvlsky == 1)) goto L2;
            v0_gr = 110;
            v1_gg = 160;
            v2_gb = 70;
            v3_dr = 150;
            v4_dg = 100;
            v5_db = 70;
            v6_er = 120;
            v7_eg = 80;
            v8_eb = 56;
            goto L3;
            L2: ;
            v0_gr = 96;
            v1_gg = 186;
            v2_gb = 80;
            v3_dr = 160;
            v4_dg = 112;
            v5_db = 72;
            v6_er = 128;
            v7_eg = 88;
            v8_eb = 58;
            L3: ;
            L1: ;
            P.g_gcursor = 0;
            v9_sx = 0;
            goto L4;
            L5: ;
            v10_wx = P.g_camx + (float)v9_sx + 2f;
            B.Statement = 1364;
            v11_gy = global::Bolt.Blitz.BlitzConvert.ToInt(P.F_groundyat(v10_wx) - P.g_camy);
            if (!(v11_gy < P.g_gh)) goto L6;
            B.Statement = 1366;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, v3_dr, v4_dg, v5_db);
            B.Statement = 1367;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v9_sx, v11_gy, 4, P.g_gh - v11_gy, 1);
            B.Statement = 1368;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, v6_er, v7_eg, v8_eb);
            if (!(v11_gy + 46 < P.g_gh)) goto L7;
            B.Statement = 1370;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v9_sx, v11_gy + 46, 4, P.g_gh - v11_gy - 46, 1);
            L7: ;
            B.Statement = 1371;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, v0_gr, v1_gg, v2_gb);
            B.Statement = 1372;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v9_sx, v11_gy - 2, 4, 14, 1);
            B.Statement = 1373;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_gr * 0.7f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_gg * 0.7f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v2_gb * 0.7f));
            B.Statement = 1374;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v9_sx, v11_gy + 12, 4, 3, 1);
            L6: ;
            v9_sx = v9_sx + 4;
            L4: ;
            if (!(v9_sx > P.g_gw)) goto L5;
            return t12;
        }
    }

    public static int F_drawdecos()
    {
        unchecked
        {
            int v0_w = default;
            T_deco v1_d = default;
            float t2 = default;
            float t3 = default;
            int t4 = default;
            int t5 = default;
            int t6 = default;
            int t7 = default;
            int t8 = default;
            int t9 = default;
            int t10 = default;
            int t11 = default;
            int t12 = default;
            T_deco t13 = default;
            int t14 = default;
            v0_w = default(int);
            v1_d = default(T_deco);
            t14 = default(int);
            v0_w = P.g_gw;
            B.Statement = 1377;
            t13 = B.First<T_deco>(P.l_deco);
            v1_d = t13;
            if ((object)t13 == null) goto L0;
            L1: ;
            B.Statement = 1378;
            if (!((P.Seq(t2 = P.g_camx - 120f, !(B.Live<T_deco>(v1_d).f_x <= t2) ? 1 : 0) & P.Seq(t3 = P.g_camx + (float)v0_w + 120f, B.Live<T_deco>(v1_d).f_x < t3 ? 1 : 0)) != 0)) goto L2;
            if (!(P.g_lvlnight != 0)) goto L3;
            B.Statement = 1380;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 16, 26, 26);
            B.Statement = 1381;
            if (!(B.Live<T_deco>(v1_d).f_img == P.g_imgtree)) goto L4;
            B.Statement = 1382;
            t4 = global::Bolt.Blitz.BlitzConvert.ToInt(B.Live<T_deco>(v1_d).f_y - 70f);
            t5 = global::Bolt.Blitz.BlitzConvert.ToInt(B.Live<T_deco>(v1_d).f_x - 4f);
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, t5, t4, 8, 70, 1);
            B.Statement = 1383;
            t6 = global::Bolt.Blitz.BlitzConvert.ToInt(B.Live<T_deco>(v1_d).f_y - 150f);
            t7 = global::Bolt.Blitz.BlitzConvert.ToInt(B.Live<T_deco>(v1_d).f_x - 38f);
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, t7, t6, 76, 90, 1);
            goto L5;
            L4: ;
            B.Statement = 1384;
            t8 = global::Bolt.Blitz.BlitzConvert.ToInt(B.Live<T_deco>(v1_d).f_y - 36f);
            t9 = global::Bolt.Blitz.BlitzConvert.ToInt(B.Live<T_deco>(v1_d).f_x - 38f);
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, t9, t8, 76, 36, 1);
            L5: ;
            goto L6;
            L3: ;
            B.Statement = 1385;
            t10 = global::Bolt.Blitz.BlitzConvert.ToInt(B.Live<T_deco>(v1_d).f_y);
            t11 = global::Bolt.Blitz.BlitzConvert.ToInt(B.Live<T_deco>(v1_d).f_x);
            t12 = B.Live<T_deco>(v1_d).f_img;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, t12, t11, t10, 0);
            L6: ;
            L2: ;
            B.Statement = 1386;
            t13 = B.EachNext<T_deco>(v1_d);
            v1_d = t13;
            if ((object)t13 != null) goto L1;
            L0: ;
            return t14;
        }
    }

    public static int F_drawprops()
    {
        unchecked
        {
            T_prop v0_p = default;
            float v1_x = default;
            int t2 = default;
            int t3 = default;
            int t4 = default;
            float t5 = default;
            int t6 = default;
            int t7 = default;
            T_prop t8 = default;
            int t9 = default;
            v0_p = default(T_prop);
            v1_x = default(float);
            t9 = default(int);
            B.Statement = 1387;
            t8 = B.First<T_prop>(P.l_prop);
            v0_p = t8;
            if ((object)t8 == null) goto L0;
            L1: ;
            B.Statement = 1388;
            v1_x = global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, B.Live<T_prop>(v0_p).f_body);
            if (!(((!(v1_x <= P.g_camx - 400f) ? 1 : 0) & (v1_x < P.g_camx + (float)P.g_gw + 400f ? 1 : 0)) != 0)) goto L2;
            B.Statement = 1390;
            if (!(B.Live<T_prop>(v0_p).f_kind == 2)) goto L3;
            if (!(P.g_lvlnight != 0)) goto L4;
            B.Statement = 1392;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 50, 50, 60);
            goto L5;
            L4: ;
            B.Statement = 1393;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 110, 100, 95);
            L5: ;
            B.Statement = 1394;
            t2 = global::Bolt.Blitz.BlitzConvert.ToInt(B.Live<T_prop>(v0_p).f_x - 6f);
            t3 = global::Bolt.Blitz.BlitzConvert.ToInt(B.At(P.F_groundyat(B.Live<T_prop>(v0_p).f_x), 1394) - B.Live<T_prop>(v0_p).f_y + 30f);
            t4 = global::Bolt.Blitz.BlitzConvert.ToInt(B.Live<T_prop>(v0_p).f_y);
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, t2, t4, 12, t3, 1);
            B.Statement = 1395;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 70, 70, 80);
            B.Statement = 1396;
            t6 = global::Bolt.Blitz.BlitzConvert.ToInt(B.Live<T_prop>(v0_p).f_y - 8f);
            t7 = global::Bolt.Blitz.BlitzConvert.ToInt(B.Live<T_prop>(v0_p).f_x - 8f);
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, t7, t6, 16, 16, 1);
            L3: ;
            B.Statement = 1397;
            global::Bolt.Blitz.BodyCommands.DrawBody(B.Runtime, B.Live<T_prop>(v0_p).f_body, 0);
            L2: ;
            B.Statement = 1398;
            t8 = B.EachNext<T_prop>(v0_p);
            v0_p = t8;
            if ((object)t8 != null) goto L1;
            L0: ;
            return t9;
        }
    }

    public static int F_drawcoins(int v0_frame)
    {
        unchecked
        {
            T_coin v1_c = default;
            float t2 = default;
            int t3 = default;
            float t4 = default;
            float t5 = default;
            int t6 = default;
            int t7 = default;
            int t8 = default;
            T_coin t9 = default;
            int t10 = default;
            v1_c = default(T_coin);
            t10 = default(int);
            B.Statement = 1399;
            t9 = B.First<T_coin>(P.l_coin);
            v1_c = t9;
            if ((object)t9 == null) goto L0;
            L1: ;
            B.Statement = 1400;
            if (!((P.Seq(t3 = P.Seq(t2 = P.g_camx - 40f, !(B.Live<T_coin>(v1_c).f_x <= t2) ? 1 : 0), (B.Live<T_coin>(v1_c).f_got == 0 ? 1 : 0) & t3) & P.Seq(t4 = P.g_camx + (float)P.g_gw + 40f, B.Live<T_coin>(v1_c).f_x < t4 ? 1 : 0)) != 0)) goto L2;
            B.Statement = 1401;
            t6 = global::Bolt.Blitz.BlitzConvert.ToInt(P.Seq(t5 = global::Bolt.Blitz.MathCommands.Sin((float)(v0_frame * 4) + B.Live<T_coin>(v1_c).f_x) * 3f, B.Live<T_coin>(v1_c).f_y + t5));
            t7 = global::Bolt.Blitz.BlitzConvert.ToInt(B.Live<T_coin>(v1_c).f_x);
            t8 = P.g_imgcoin;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, t8, t7, t6, 0);
            L2: ;
            B.Statement = 1402;
            t9 = B.EachNext<T_coin>(v1_c);
            v1_c = t9;
            if ((object)t9 != null) goto L1;
            L0: ;
            return t10;
        }
    }

    public static int F_drawfinish()
    {
        unchecked
        {
            float v0_gy = default;
            int t1 = default;
            v0_gy = default(float);
            t1 = default(int);
            B.Statement = 1403;
            v0_gy = P.F_groundyat(P.g_lvlfinishx);
            B.Statement = 1404;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, P.g_imgflag, global::Bolt.Blitz.BlitzConvert.ToInt(P.g_lvlfinishx), global::Bolt.Blitz.BlitzConvert.ToInt(v0_gy + 4f), 0);
            return t1;
        }
    }

    public static int F_setcargo(int v0_k1, int v1_k2, int v2_k3, int v3_k4, int v4_k5, int v5_k6)
    {
        unchecked
        {
            int t6 = default;
            t6 = default(int);
            P.g_cargokindn = 0;
            B.Statement = 1406;
            P.F_addcargokind(v0_k1);
            B.Statement = 1407;
            P.F_addcargokind(v1_k2);
            B.Statement = 1408;
            P.F_addcargokind(v2_k3);
            B.Statement = 1409;
            P.F_addcargokind(v3_k4);
            B.Statement = 1410;
            P.F_addcargokind(v4_k5);
            B.Statement = 1411;
            P.F_addcargokind(v5_k6);
            return t6;
        }
    }

    public static int F_addcargokind(int v0_k)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            if (!(v0_k == 0)) goto L0;
            t1 = default(int);
            goto L1;
            L0: ;
            P.g_cargokindn = P.g_cargokindn + 1;
            B.Statement = 1415;
            P.a_cargokinds[P.g_cargokindn] = v0_k;
            L1: ;
            return t1;
        }
    }

    public static int F_botzone(float v0_len, float v1_speed, int v2_boost)
    {
        unchecked
        {
            int t3 = default;
            t3 = default(int);
            if (!(P.g_zonen >= 64)) goto L0;
            t3 = default(int);
            goto L1;
            L0: ;
            B.Statement = 1418;
            P.a_zonex0[P.g_zonen] = P.g_bx;
            B.Statement = 1419;
            P.a_zonex1[P.g_zonen] = P.g_bx + v0_len;
            B.Statement = 1420;
            P.a_zonespeed[P.g_zonen] = v1_speed;
            B.Statement = 1421;
            P.a_zoneboost[P.g_zonen] = v2_boost;
            P.g_zonen = P.g_zonen + 1;
            L1: ;
            return t3;
        }
    }

    public static int F_startlevel(int v0_n)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            B.Statement = 1423;
            P.F_endlevel();
            P.g_lvlnum = v0_n;
            P.g_lvlnight = 0;
            P.g_lvlsky = 0;
            P.g_lvlhint = "";
            P.g_lvlname = "Level " + global::Bolt.Blitz.BlitzConvert.ToString(v0_n);
            P.g_lvlgoldtime = 60f;
            P.g_lvlsilvertime = 90f;
            P.g_zonen = 0;
            P.g_botdefaultspeed = 320f;
            P.g_bseed = v0_n * 1013;
            B.Statement = 1434;
            global::Bolt.Blitz.BodyCommands.BodyGravity(B.Runtime, 0f, 720f);
            P.g_lvlstartx = 0f;
            P.g_lvlstarty = 500f;
            B.Statement = 1437;
            P.F_buildlevel(v0_n);
            B.Statement = 1438;
            P.F_finishground(P.g_lvlnight);
            B.Statement = 1439;
            P.g_lvlstarty = P.F_groundyat(P.g_lvlstartx) - 66f - (float)P.g_benchdrop;
            B.Statement = 1440;
            P.F_makecart(P.g_lvlstartx, P.g_lvlstarty);
            B.Statement = 1441;
            P.F_makecargo();
            P.g_levelframes = 0;
            P.g_playresult = 0;
            P.g_failreason = "";
            P.g_finishframes = 0;
            P.g_coinsgot = 0;
            P.g_maxglassdv = 0f;
            P.g_stepcount = 0;
            P.g_hinttimer = 6f;
            P.g_camx = P.g_lvlstartx - (float)P.g_gw * 0.35f;
            P.g_camy = P.g_lvlstarty - (float)P.g_gh * 0.58f;
            return t1;
        }
    }

    public static int F_makecargo()
    {
        unchecked
        {
            int v0_slot = default;
            int v1_i = default;
            T_cargo v2_c = default;
            int t3 = default;
            int v4_img = default;
            float v5_mass = default;
            int t6 = default;
            int v7_col = default;
            int v8_row = default;
            float v9_lx = default;
            float v10_ly = default;
            float t11 = default;
            float t12 = default;
            int t13 = default;
            int t14 = default;
            v0_slot = default(int);
            v1_i = default(int);
            v2_c = default(T_cargo);
            v4_img = default(int);
            v5_mass = default(float);
            v7_col = default(int);
            v8_row = default(int);
            v9_lx = default(float);
            v10_ly = default(float);
            t14 = default(int);
            P.g_cargototal = P.g_cargokindn;
            P.g_cargokept = P.g_cargokindn;
            P.g_cargolost = 0;
            v0_slot = 0;
            v1_i = 1;
            goto L0;
            L1: ;
            B.Statement = 1457;
            v2_c = B.NewObject<T_cargo>(P.l_cargo, new T_cargo());
            B.Statement = 1458;
            t3 = P.a_cargokinds[v1_i];
            B.Live<T_cargo>(v2_c).f_kind = t3;
            B.Statement = 1461;
            switch (B.Live<T_cargo>(v2_c).f_kind)
            {
                case 1: goto L2;
                case 2: goto L3;
            }
            v4_img = P.g_imgglass;
            v5_mass = 0.4f;
            goto L4;
            L2: ;
            v4_img = P.g_imgcrate;
            v5_mass = 0.5f;
            goto L4;
            L3: ;
            v4_img = P.g_imgbarrel;
            v5_mass = 0.7f;
            goto L4;
            L4: ;
            if (!(P.g_lvlnight != 0)) goto L5;
            B.Statement = 1469;
            switch (B.Live<T_cargo>(v2_c).f_kind)
            {
                case 1: goto L6;
                case 2: goto L7;
            }
            v4_img = P.g_imgglassn;
            goto L8;
            L6: ;
            v4_img = P.g_imgcraten;
            goto L8;
            L7: ;
            v4_img = P.g_imgbarreln;
            goto L8;
            L8: ;
            L5: ;
            B.Statement = 1473;
            B.Live<T_cargo>(v2_c).f_img = v4_img;
            B.Statement = 1474;
            t6 = global::Bolt.Blitz.BodyCommands.CreateBody(B.Runtime, v4_img, v5_mass, 3);
            B.Live<T_cargo>(v2_c).f_body = t6;
            B.Statement = 1475;
            v7_col = B.Modulo(v1_i - 1, 3);
            B.Statement = 1476;
            v8_row = B.Divide(v1_i - 1, 3);
            v9_lx = (float)(-54 + v7_col * 38);
            B.Statement = 1478;
            v10_ly = (float)(-6 - (global::Bolt.Blitz.ImageCommands.ImageHeight(B.Runtime, v4_img) >> 1) - 1 - v8_row * 34);
            B.Statement = 1479;
            t11 = P.g_lvlstartx + v9_lx;
            t12 = P.g_lvlstarty + v10_ly;
            t13 = B.Live<T_cargo>(v2_c).f_body;
            global::Bolt.Blitz.BodyCommands.PositionBody(B.Runtime, t13, t11, t12);
            B.Statement = 1480;
            global::Bolt.Blitz.BodyCommands.BodyFriction(B.Runtime, B.Live<T_cargo>(v2_c).f_body, 0.7f);
            B.Statement = 1481;
            global::Bolt.Blitz.BodyCommands.BodyBounce(B.Runtime, B.Live<T_cargo>(v2_c).f_body, 0.05f);
            v1_i = v1_i + 1;
            L0: ;
            if (!(v1_i > P.g_cargokindn)) goto L1;
            return t14;
        }
    }

    public static int F_endlevel()
    {
        unchecked
        {
            T_cargo v0_c = default;
            T_cargo t1 = default;
            T_prop v2_p = default;
            T_prop t3 = default;
            int v4_i = default;
            int t5 = default;
            v0_c = default(T_cargo);
            v2_p = default(T_prop);
            v4_i = default(int);
            t5 = default(int);
            B.Statement = 1483;
            P.F_freecart();
            B.Statement = 1484;
            t1 = B.First<T_cargo>(P.l_cargo);
            v0_c = t1;
            if ((object)t1 == null) goto L0;
            L1: ;
            B.Statement = 1485;
            if (!(B.Live<T_cargo>(v0_c).f_body != 0)) goto L2;
            B.Statement = 1486;
            global::Bolt.Blitz.BodyCommands.FreeBody(B.Runtime, B.Live<T_cargo>(v0_c).f_body);
            L2: ;
            B.Statement = 1487;
            B.Delete(v0_c);
            B.Statement = 1488;
            t1 = B.EachNext<T_cargo>(v0_c);
            v0_c = t1;
            if ((object)t1 != null) goto L1;
            L0: ;
            B.Statement = 1489;
            t3 = B.First<T_prop>(P.l_prop);
            v2_p = t3;
            if ((object)t3 == null) goto L3;
            L4: ;
            B.Statement = 1490;
            global::Bolt.Blitz.BodyCommands.FreeBody(B.Runtime, B.Live<T_prop>(v2_p).f_body);
            B.Statement = 1491;
            t3 = B.EachNext<T_prop>(v2_p);
            v2_p = t3;
            if ((object)t3 != null) goto L4;
            L3: ;
            v4_i = 0;
            goto L5;
            L6: ;
            B.Statement = 1493;
            if (!(P.a_gline[v4_i] != 0)) goto L7;
            B.Statement = 1494;
            global::Bolt.Blitz.BodyCommands.FreeBody(B.Runtime, P.a_gline[v4_i]);
            B.Statement = 1495;
            P.a_gline[v4_i] = 0;
            L7: ;
            v4_i = v4_i + 1;
            L5: ;
            if (!(v4_i > P.g_gn - 1)) goto L6;
            if (!(P.g_walll != 0)) goto L8;
            B.Statement = 1498;
            global::Bolt.Blitz.BodyCommands.FreeBody(B.Runtime, P.g_walll);
            P.g_walll = 0;
            L8: ;
            if (!(P.g_wallr != 0)) goto L9;
            B.Statement = 1501;
            global::Bolt.Blitz.BodyCommands.FreeBody(B.Runtime, P.g_wallr);
            P.g_wallr = 0;
            L9: ;
            B.Statement = 1503;
            P.F_clearworld();
            return t5;
        }
    }

    public static int F_playstep(int v0_useinput)
    {
        unchecked
        {
            int t1 = default;
            float v2_x = default;
            float v3_y = default;
            float t4 = default;
            float t5 = default;
            float t6 = default;
            t1 = default(int);
            v2_x = default(float);
            v3_y = default(float);
            if (!(v0_useinput != 0)) goto L0;
            if (!(P.g_autotest != 0)) goto L1;
            B.Statement = 1506;
            P.F_botinput();
            goto L2;
            L1: ;
            B.Statement = 1507;
            P.F_readkeys();
            L2: ;
            goto L3;
            L0: ;
            P.g_inright = 0;
            P.g_inleft = 0;
            P.g_inboost = 0;
            L3: ;
            if (!(((P.g_playresult != 0 ? 1 : 0) | (P.g_finishframes > 0 ? 1 : 0)) != 0)) goto L4;
            P.g_inright = 0;
            P.g_inleft = 0;
            P.g_inboost = 0;
            L4: ;
            B.Statement = 1515;
            P.g_lastboost = P.F_drivecart();
            B.Statement = 1516;
            global::Bolt.Blitz.BodyCommands.UpdateBodies(B.Runtime, 1f);
            P.g_stepcount = P.g_stepcount + 1;
            if (!((v0_useinput & (P.g_playresult == 0 ? 1 : 0) & (P.g_finishframes == 0 ? 1 : 0)) != 0)) goto L5;
            P.g_levelframes = P.g_levelframes + 1;
            L5: ;
            B.Statement = 1520;
            P.F_updatelogdrops(global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, P.g_cartfloor));
            B.Statement = 1521;
            P.F_checkcargo();
            B.Statement = 1522;
            P.F_checkcoins();
            B.Statement = 1523;
            P.F_updatesparks(0.016666668f);
            if (!(((!(P.g_hinttimer <= 0f) ? 1 : 0) & v0_useinput) != 0)) goto L6;
            P.g_hinttimer = P.g_hinttimer - 0.016666668f;
            L6: ;
            B.Statement = 1526;
            P.F_enginesound(B.Abs(global::Bolt.Blitz.BodyCommands.BodySpin(B.Runtime, P.g_cartwheelr)) * 3.1415927f / 180f * 24f / P.g_carttopspeed, P.g_inright | P.g_inleft);
            if (!(P.g_playresult != 0)) goto L7;
            t1 = default(int);
            goto L8;
            L7: ;
            B.Statement = 1529;
            v2_x = global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, P.g_cartfloor);
            B.Statement = 1530;
            v3_y = global::Bolt.Blitz.BodyCommands.BodyY(B.Runtime, P.g_cartfloor);
            if (!(P.g_finishframes > 0)) goto L9;
            P.g_finishframes = P.g_finishframes + 1;
            if (!(P.g_finishframes > 70)) goto L10;
            if (!(P.g_cargokept > 0)) goto L11;
            P.g_playresult = 1;
            goto L12;
            L11: ;
            P.g_playresult = 2;
            P.g_failreason = "All the cargo was lost.";
            L12: ;
            L10: ;
            t1 = default(int);
            goto L8;
            L9: ;
            if (!(((!(v2_x <= P.g_lvlfinishx) ? 1 : 0) & (P.g_cartupsideframes == 0 ? 1 : 0)) != 0)) goto L13;
            B.Statement = 1540;
            P.F_countkeptnow();
            P.g_finishframes = 1;
            B.Statement = 1542;
            P.F_playsfx(P.g_sndwin, 1f);
            B.Statement = 1543;
            t4 = B.At(P.F_groundyat(P.g_lvlfinishx), 1543) - 100f;
            t5 = P.g_lvlfinishx;
            P.F_addsparks(t5, t4, 40, 255, 220, 80, 400f);
            t1 = default(int);
            goto L8;
            L13: ;
            if (!(P.g_cargokept == 0)) goto L14;
            P.g_playresult = 2;
            P.g_failreason = "All the cargo was lost.";
            B.Statement = 1548;
            P.F_playsfx(P.g_sndfail, 1f);
            t1 = default(int);
            goto L8;
            L14: ;
            if (!(P.g_cartupsideframes > 75)) goto L15;
            P.g_playresult = 2;
            P.g_failreason = "The cart landed upside down.";
            B.Statement = 1553;
            P.F_playsfx(P.g_sndfail, 1f);
            t1 = default(int);
            goto L8;
            L15: ;
            if (!!(v3_y <= P.g_lvlkilly)) goto L16;
            P.g_playresult = 2;
            P.g_failreason = "The cart fell into a gorge.";
            B.Statement = 1558;
            P.F_playsfx(P.g_sndfail, 1f);
            t1 = default(int);
            goto L8;
            L16: ;
            L8: ;
            return t1;
        }
    }

    public static int F_readkeys()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            B.Statement = 1560;
            P.g_inright = global::Bolt.Blitz.InputCommands.KeyDown(B.Runtime, 205) | global::Bolt.Blitz.InputCommands.KeyDown(B.Runtime, 32);
            B.Statement = 1561;
            P.g_inleft = global::Bolt.Blitz.InputCommands.KeyDown(B.Runtime, 203) | global::Bolt.Blitz.InputCommands.KeyDown(B.Runtime, 30);
            B.Statement = 1562;
            P.g_inboost = global::Bolt.Blitz.InputCommands.KeyDown(B.Runtime, 200) | global::Bolt.Blitz.InputCommands.KeyDown(B.Runtime, 17);
            return t0;
        }
    }

    public static int F_inbed(T_cargo v0_c)
    {
        unchecked
        {
            float v1_a = default;
            float v2_dx = default;
            float v3_dy = default;
            float v4_lx = default;
            float v5_ly = default;
            int t6 = default;
            v1_a = default(float);
            v2_dx = default(float);
            v3_dy = default(float);
            v4_lx = default(float);
            v5_ly = default(float);
            t6 = default(int);
            B.Statement = 1563;
            v1_a = global::Bolt.Blitz.BodyCommands.BodyAngle(B.Runtime, P.g_cartfloor);
            B.Statement = 1564;
            v2_dx = global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, B.Live<T_cargo>(v0_c).f_body) - global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, P.g_cartfloor);
            B.Statement = 1565;
            v3_dy = global::Bolt.Blitz.BodyCommands.BodyY(B.Runtime, B.Live<T_cargo>(v0_c).f_body) - global::Bolt.Blitz.BodyCommands.BodyY(B.Runtime, P.g_cartfloor);
            B.Statement = 1566;
            v4_lx = v2_dx * global::Bolt.Blitz.MathCommands.Cos(v1_a) + v3_dy * global::Bolt.Blitz.MathCommands.Sin(v1_a);
            B.Statement = 1567;
            v5_ly = -v2_dx * global::Bolt.Blitz.MathCommands.Sin(v1_a) + v3_dy * global::Bolt.Blitz.MathCommands.Cos(v1_a);
            t6 = (!(v4_lx <= -86f) ? 1 : 0) & (v4_lx < 86f ? 1 : 0) & (!(v5_ly <= -130f) ? 1 : 0) & (v5_ly < 14f ? 1 : 0);
            goto L0;
            L0: ;
            return t6;
        }
    }

    public static int F_checkcargo()
    {
        unchecked
        {
            T_cargo v0_c = default;
            float v1_vx = default;
            float v2_vy = default;
            float v3_dvx = default;
            float v4_dvy = default;
            float v5_dv = default;
            int v6_snd = default;
            float t7 = default;
            int t8 = default;
            float t9 = default;
            int t10 = default;
            int t11 = default;
            T_cargo t12 = default;
            int t13 = default;
            v0_c = default(T_cargo);
            v1_vx = default(float);
            v2_vy = default(float);
            v3_dvx = default(float);
            v4_dvy = default(float);
            v5_dv = default(float);
            v6_snd = default(int);
            t13 = default(int);
            B.Statement = 1569;
            t12 = B.First<T_cargo>(P.l_cargo);
            v0_c = t12;
            if ((object)t12 == null) goto L0;
            L1: ;
            B.Statement = 1570;
            if (!(B.Live<T_cargo>(v0_c).f_lost == 0)) goto L2;
            B.Statement = 1571;
            v1_vx = global::Bolt.Blitz.BodyCommands.BodyVelocityX(B.Runtime, B.Live<T_cargo>(v0_c).f_body);
            B.Statement = 1572;
            v2_vy = global::Bolt.Blitz.BodyCommands.BodyVelocityY(B.Runtime, B.Live<T_cargo>(v0_c).f_body);
            if (!(P.g_stepcount > 2)) goto L3;
            B.Statement = 1574;
            v3_dvx = v1_vx - B.Live<T_cargo>(v0_c).f_lvx;
            B.Statement = 1575;
            v4_dvy = v2_vy - B.Live<T_cargo>(v0_c).f_lvy - 12f;
            B.Statement = 1576;
            v5_dv = global::Bolt.Blitz.MathCommands.Sqr(v3_dvx * v3_dvx + v4_dvy * v4_dvy);
            B.Statement = 1577;
            if (!(B.Live<T_cargo>(v0_c).f_kind == 3)) goto L4;
            if (!!(v5_dv <= P.g_maxglassdv)) goto L5;
            P.g_maxglassdv = v5_dv;
            L5: ;
            if (!!(v5_dv <= 560f)) goto L6;
            B.Statement = 1581;
            P.F_breakglass(v0_c);
            L6: ;
            goto L7;
            L4: ;
            B.Statement = 1582;
            if (!(((!(v5_dv <= 260f) ? 1 : 0) & (global::Bolt.Blitz.BodyCommands.CountBodyCollisions(B.Runtime, B.Live<T_cargo>(v0_c).f_body) > 0 ? 1 : 0)) != 0)) goto L8;
            v6_snd = P.g_sndthud;
            B.Statement = 1584;
            if (!(B.Live<T_cargo>(v0_c).f_kind == 2)) goto L9;
            v6_snd = P.g_sndclang;
            L9: ;
            B.Statement = 1586;
            t7 = B.At(P.F_min(1f, v5_dv / 700f), 1586);
            t8 = v6_snd;
            P.F_playsfx(t8, t7);
            L8: ;
            L7: ;
            L3: ;
            B.Statement = 1587;
            if (!(B.Live<T_cargo>(v0_c).f_lost == 0)) goto L10;
            B.Statement = 1588;
            B.Live<T_cargo>(v0_c).f_lvx = v1_vx;
            B.Statement = 1589;
            B.Live<T_cargo>(v0_c).f_lvy = v2_vy;
            L10: ;
            B.Statement = 1590;
            if (!(B.Live<T_cargo>(v0_c).f_lost == 0)) goto L11;
            B.Statement = 1591;
            if (!(P.F_inbed(v0_c) != 0)) goto L12;
            B.Statement = 1592;
            B.Live<T_cargo>(v0_c).f_outframes = 0;
            goto L13;
            L12: ;
            B.Statement = 1593;
            t10 = B.Live<T_cargo>(v0_c).f_outframes + 1;
            B.Live<T_cargo>(v0_c).f_outframes = t10;
            L13: ;
            B.Statement = 1594;
            if (!(P.Seq(t11 = !(global::Bolt.Blitz.BodyCommands.BodyY(B.Runtime, B.Live<T_cargo>(v0_c).f_body) <= P.g_lvlkilly) ? 1 : 0, (B.Live<T_cargo>(v0_c).f_outframes > 40 ? 1 : 0) | t11) != 0)) goto L14;
            B.Statement = 1595;
            B.Live<T_cargo>(v0_c).f_lost = 1;
            P.g_cargolost = P.g_cargolost + 1;
            P.g_cargokept = P.g_cargokept - 1;
            B.Statement = 1598;
            P.F_playsfx(P.g_sndthud, 1f);
            L14: ;
            L11: ;
            L2: ;
            B.Statement = 1599;
            t12 = B.EachNext<T_cargo>(v0_c);
            v0_c = t12;
            if ((object)t12 != null) goto L1;
            L0: ;
            return t13;
        }
    }

    public static int F_breakglass(T_cargo v0_c)
    {
        unchecked
        {
            float t1 = default;
            float t2 = default;
            int t3 = default;
            t3 = default(int);
            B.Statement = 1600;
            t1 = global::Bolt.Blitz.BodyCommands.BodyY(B.Runtime, B.Live<T_cargo>(v0_c).f_body);
            t2 = global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, B.Live<T_cargo>(v0_c).f_body);
            P.F_addsparks(t2, t1, 36, 200, 235, 250, 420f);
            B.Statement = 1601;
            P.F_playsfx(P.g_sndglass, 1f);
            B.Statement = 1602;
            global::Bolt.Blitz.BodyCommands.FreeBody(B.Runtime, B.Live<T_cargo>(v0_c).f_body);
            B.Statement = 1603;
            B.Live<T_cargo>(v0_c).f_body = 0;
            B.Statement = 1604;
            B.Live<T_cargo>(v0_c).f_lost = 1;
            B.Statement = 1605;
            B.Live<T_cargo>(v0_c).f_broken = 1;
            P.g_cargolost = P.g_cargolost + 1;
            P.g_cargokept = P.g_cargokept - 1;
            return t3;
        }
    }

    public static int F_countkeptnow()
    {
        unchecked
        {
            T_cargo v0_c = default;
            T_cargo t1 = default;
            int t2 = default;
            v0_c = default(T_cargo);
            t2 = default(int);
            B.Statement = 1608;
            t1 = B.First<T_cargo>(P.l_cargo);
            v0_c = t1;
            if ((object)t1 == null) goto L0;
            L1: ;
            B.Statement = 1609;
            if (!(B.Live<T_cargo>(v0_c).f_lost == 0)) goto L2;
            B.Statement = 1610;
            if (!(P.F_inbed(v0_c) == 0)) goto L3;
            B.Statement = 1611;
            B.Live<T_cargo>(v0_c).f_lost = 1;
            P.g_cargolost = P.g_cargolost + 1;
            P.g_cargokept = P.g_cargokept - 1;
            L3: ;
            L2: ;
            B.Statement = 1614;
            t1 = B.EachNext<T_cargo>(v0_c);
            v0_c = t1;
            if ((object)t1 != null) goto L1;
            L0: ;
            return t2;
        }
    }

    public static int F_checkcoins()
    {
        unchecked
        {
            float v0_x = default;
            float v1_y = default;
            T_coin v2_c = default;
            float t3 = default;
            float t4 = default;
            T_coin t5 = default;
            int t6 = default;
            v0_x = default(float);
            v1_y = default(float);
            v2_c = default(T_coin);
            t6 = default(int);
            B.Statement = 1615;
            v0_x = global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, P.g_cartfloor);
            B.Statement = 1616;
            v1_y = global::Bolt.Blitz.BodyCommands.BodyY(B.Runtime, P.g_cartfloor) - 20f;
            B.Statement = 1617;
            t5 = B.First<T_coin>(P.l_coin);
            v2_c = t5;
            if ((object)t5 == null) goto L0;
            L1: ;
            B.Statement = 1618;
            if (!(B.Live<T_coin>(v2_c).f_got == 0)) goto L2;
            B.Statement = 1619;
            if (!(((B.Abs(B.Live<T_coin>(v2_c).f_x - v0_x) < 95f ? 1 : 0) & (B.Abs(B.Live<T_coin>(v2_c).f_y - v1_y) < 70f ? 1 : 0)) != 0)) goto L3;
            B.Statement = 1620;
            B.Live<T_coin>(v2_c).f_got = 1;
            P.g_coinsgot = P.g_coinsgot + 1;
            B.Statement = 1622;
            P.F_playsfx(P.g_sndcoin, 0.6f);
            B.Statement = 1623;
            t3 = B.Live<T_coin>(v2_c).f_y;
            t4 = B.Live<T_coin>(v2_c).f_x;
            P.F_addsparks(t4, t3, 8, 255, 220, 80, 200f);
            L3: ;
            L2: ;
            B.Statement = 1624;
            t5 = B.EachNext<T_coin>(v2_c);
            v2_c = t5;
            if ((object)t5 != null) goto L1;
            L0: ;
            return t6;
        }
    }

    public static int F_updatecamera(int v0_snap)
    {
        unchecked
        {
            float v1_x = default;
            float v2_y = default;
            float t3 = default;
            float v4_tx = default;
            float v5_ty = default;
            float t6 = default;
            int t7 = default;
            v1_x = default(float);
            v2_y = default(float);
            v4_tx = default(float);
            v5_ty = default(float);
            t7 = default(int);
            B.Statement = 1625;
            v1_x = global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, P.g_cartfloor);
            B.Statement = 1626;
            v2_y = global::Bolt.Blitz.BodyCommands.BodyY(B.Runtime, P.g_cartfloor);
            B.Statement = 1627;
            v4_tx = P.Seq(t3 = P.F_clamp(global::Bolt.Blitz.BodyCommands.BodyVelocityX(B.Runtime, P.g_cartfloor) * 0.35f, -150f, 200f), v1_x - (float)P.g_gw * 0.35f + t3);
            v5_ty = v2_y - (float)P.g_gh * 0.58f;
            if (!(v0_snap != 0)) goto L0;
            P.g_camx = v4_tx;
            P.g_camy = v5_ty;
            goto L1;
            L0: ;
            P.g_camx = P.g_camx + (v4_tx - P.g_camx) * 0.08f;
            P.g_camy = P.g_camy + (v5_ty - P.g_camy) * 0.1f;
            L1: ;
            B.Statement = 1634;
            if (!P.Seq(t6 = P.a_gx[0] + 40f, P.g_camx < t6)) goto L2;
            B.Statement = 1635;
            P.g_camx = P.a_gx[0] + 40f;
            L2: ;
            return t7;
        }
    }

    public static int F_drawlevel(int v0_frame)
    {
        unchecked
        {
            T_cargo v1_c = default;
            T_cargo t2 = default;
            int t3 = default;
            int t4 = default;
            int t5 = default;
            int t6 = default;
            v1_c = default(T_cargo);
            t6 = default(int);
            B.Statement = 1636;
            global::Bolt.Blitz.DrawCommands.Origin(B.Runtime, 0, 0);
            B.Statement = 1637;
            P.F_drawsky();
            B.Statement = 1638;
            P.F_drawclouds();
            B.Statement = 1639;
            P.F_drawhills();
            B.Statement = 1640;
            global::Bolt.Blitz.DrawCommands.Origin(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt(-P.g_camx), global::Bolt.Blitz.BlitzConvert.ToInt(-P.g_camy));
            B.Statement = 1641;
            P.F_drawdecos();
            B.Statement = 1642;
            global::Bolt.Blitz.DrawCommands.Origin(B.Runtime, 0, 0);
            B.Statement = 1643;
            P.F_drawground();
            B.Statement = 1644;
            global::Bolt.Blitz.DrawCommands.Origin(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt(-P.g_camx), global::Bolt.Blitz.BlitzConvert.ToInt(-P.g_camy));
            B.Statement = 1645;
            P.F_drawfinish();
            B.Statement = 1646;
            P.F_drawprops();
            B.Statement = 1647;
            P.F_drawcoins(v0_frame);
            B.Statement = 1648;
            t2 = B.First<T_cargo>(P.l_cargo);
            v1_c = t2;
            if ((object)t2 == null) goto L0;
            L1: ;
            B.Statement = 1649;
            if (!(B.Live<T_cargo>(v1_c).f_body != 0)) goto L2;
            B.Statement = 1650;
            global::Bolt.Blitz.BodyCommands.DrawBody(B.Runtime, B.Live<T_cargo>(v1_c).f_body, 0);
            L2: ;
            B.Statement = 1651;
            t2 = B.EachNext<T_cargo>(v1_c);
            v1_c = t2;
            if ((object)t2 != null) goto L1;
            L0: ;
            B.Statement = 1652;
            P.F_drawcart();
            B.Statement = 1653;
            P.F_drawsparks();
            if (!(P.g_lvlnight != 0)) goto L3;
            B.Statement = 1655;
            P.F_makenightimage();
            B.Statement = 1656;
            t3 = global::Bolt.Blitz.BlitzConvert.ToInt(global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, P.g_cartfloor) + 40f);
            t4 = global::Bolt.Blitz.BlitzConvert.ToInt(global::Bolt.Blitz.BodyCommands.BodyY(B.Runtime, P.g_cartfloor) - 10f);
            t5 = P.g_imgdark;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, t5, t3, t4, 0);
            B.Statement = 1657;
            global::Bolt.Blitz.DrawCommands.Origin(B.Runtime, 0, 0);
            B.Statement = 1658;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, P.g_imgmoon, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gw * 0.78f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.18f), 0);
            L3: ;
            B.Statement = 1659;
            global::Bolt.Blitz.DrawCommands.Origin(B.Runtime, 0, 0);
            return t6;
        }
    }

    public static int F_drawhud()
    {
        unchecked
        {
            string t0 = default;
            int v1_x = default;
            T_cargo v2_c = default;
            int v3_img = default;
            int v4_k = default;
            T_cargo t5 = default;
            int v6_w = default;
            int t7 = default;
            v1_x = default(int);
            v2_c = default(T_cargo);
            v3_img = default(int);
            v4_k = default(int);
            v6_w = default(int);
            t7 = default(int);
            B.Statement = 1660;
            global::Bolt.Blitz.DrawCommands.Origin(B.Runtime, 0, 0);
            B.Statement = 1661;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmed);
            B.Statement = 1662;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 20, 24, 30);
            B.Statement = 1663;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 14, 12, 330, 74, 1);
            B.Statement = 1664;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 60, 70, 84);
            B.Statement = 1665;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 14, 12, 330, 74, 0);
            B.Statement = 1666;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 235, 160);
            B.Statement = 1667;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, 26, 18, global::Bolt.Blitz.BlitzConvert.ToString(P.g_lvlnum) + ". " + P.g_lvlname, 0, 0);
            B.Statement = 1668;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 230, 230, 230);
            B.Statement = 1669;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, 26, 50, B.At(P.F_formattime((float)P.g_levelframes / 60f), 1669), 0, 0);
            v1_x = 140;
            B.Statement = 1671;
            t5 = B.First<T_cargo>(P.l_cargo);
            v2_c = t5;
            if ((object)t5 == null) goto L0;
            L1: ;
            v3_img = P.g_imgcrate;
            B.Statement = 1673;
            if (!(B.Live<T_cargo>(v2_c).f_kind == 2)) goto L2;
            v3_img = P.g_imgbarrel;
            L2: ;
            B.Statement = 1675;
            if (!(B.Live<T_cargo>(v2_c).f_kind == 3)) goto L3;
            v3_img = P.g_imgglass;
            L3: ;
            B.Statement = 1677;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, v3_img, v1_x + 12, 64, 0);
            B.Statement = 1678;
            if (!(B.Live<T_cargo>(v2_c).f_lost != 0)) goto L4;
            B.Statement = 1679;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 230, 50, 40);
            v4_k = -1;
            goto L5;
            L6: ;
            B.Statement = 1681;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, v1_x + v4_k, 50, v1_x + 24 + v4_k, 78);
            B.Statement = 1682;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, v1_x + 24 + v4_k, 50, v1_x + v4_k, 78);
            v4_k = v4_k + 1;
            L5: ;
            if (!(v4_k > 1)) goto L6;
            L4: ;
            v1_x = v1_x + 32;
            B.Statement = 1685;
            t5 = B.EachNext<T_cargo>(v2_c);
            v2_c = t5;
            if ((object)t5 != null) goto L1;
            L0: ;
            B.Statement = 1686;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 20, 24, 30);
            B.Statement = 1687;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, P.g_gw - 190, 12, 176, 44, 1);
            B.Statement = 1688;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 60, 70, 84);
            B.Statement = 1689;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, P.g_gw - 190, 12, 176, 44, 0);
            B.Statement = 1690;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, P.g_imgcoin, P.g_gw - 166, 34, 0);
            B.Statement = 1691;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 220, 90);
            B.Statement = 1692;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, P.g_gw - 144, 20, global::Bolt.Blitz.BlitzConvert.ToString(P.g_coinsgot) + "  (" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_coins) + ")", 0, 0);
            B.Statement = 1693;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 20, 24, 30);
            B.Statement = 1694;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, P.g_gw - 190, 62, 176, 22, 1);
            B.Statement = 1695;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 80, 170, 255);
            B.Statement = 1696;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, P.g_gw - 186, 66, global::Bolt.Blitz.BlitzConvert.ToInt(168f * P.g_cartboost), 14, 1);
            B.Statement = 1697;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 60, 70, 84);
            B.Statement = 1698;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, P.g_gw - 190, 62, 176, 22, 0);
            B.Statement = 1699;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fonttiny);
            B.Statement = 1700;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 230, 240, 255);
            B.Statement = 1701;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, P.g_gw - 182, 67, "BOOST", 0, 0);
            if (!(((!(P.g_hinttimer <= 0f) ? 1 : 0) & (P.g_lvlhint != "" ? 1 : 0)) != 0)) goto L7;
            B.Statement = 1703;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmed);
            B.Statement = 1704;
            v6_w = global::Bolt.Blitz.TextCommands.StringWidth(B.Runtime, P.g_lvlhint) + 40;
            B.Statement = 1705;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 20, 24, 30);
            B.Statement = 1706;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, (P.g_gw >> 1) - (v6_w >> 1), P.g_gh - 70, v6_w, 40, 1);
            B.Statement = 1707;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 240, 200);
            B.Statement = 1708;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, P.g_gw >> 1, P.g_gh - 60, P.g_lvlhint, 1, 0);
            L7: ;
            return t7;
        }
    }

    public static string F_formattime(float v0_t)
    {
        unchecked
        {
            string t1 = default;
            int v2_whole = default;
            int v3_m = default;
            int v4_s = default;
            int v5_c = default;
            string v6_ss = default;
            t1 = "";
            v2_whole = default(int);
            v3_m = default(int);
            v4_s = default(int);
            v5_c = default(int);
            v6_ss = "";
            if (!(v0_t <= 0f)) goto L0;
            t1 = "0:00.0";
            goto L1;
            L0: ;
            B.Statement = 1711;
            v2_whole = global::Bolt.Blitz.BlitzConvert.ToInt(global::Bolt.Blitz.MathCommands.Floor(v0_t));
            B.Statement = 1712;
            v3_m = B.Divide(v2_whole, 60);
            B.Statement = 1713;
            v4_s = B.Modulo(v2_whole, 60);
            B.Statement = 1714;
            v5_c = global::Bolt.Blitz.BlitzConvert.ToInt(global::Bolt.Blitz.MathCommands.Floor((v0_t - (float)v2_whole) * 10f));
            v6_ss = global::Bolt.Blitz.BlitzConvert.ToString(v4_s);
            if (!(v4_s < 10)) goto L2;
            v6_ss = "0" + global::Bolt.Blitz.BlitzConvert.ToString(v4_s);
            L2: ;
            t1 = global::Bolt.Blitz.BlitzConvert.ToString(v3_m) + ":" + v6_ss + "." + global::Bolt.Blitz.BlitzConvert.ToString(v5_c);
            goto L1;
            L1: ;
            return t1;
        }
    }

    public static int F_medalfor(float v0_t, int v1_kept, int v2_total)
    {
        unchecked
        {
            int t3 = default;
            t3 = default(int);
            if (!(v1_kept <= 0)) goto L0;
            t3 = 0;
            goto L1;
            L0: ;
            if (!(((v1_kept == v2_total ? 1 : 0) & (v0_t <= P.g_lvlgoldtime ? 1 : 0)) != 0)) goto L2;
            t3 = 3;
            goto L1;
            L2: ;
            if (!(((v1_kept >= v2_total - 1 ? 1 : 0) & (v0_t <= P.g_lvlsilvertime ? 1 : 0)) != 0)) goto L3;
            t3 = 2;
            goto L1;
            L3: ;
            t3 = 1;
            goto L1;
            L1: ;
            return t3;
        }
    }

    public static string F_medalname(int v0_m)
    {
        unchecked
        {
            string t1 = default;
            t1 = "";
            switch (v0_m)
            {
                case 3: goto L0;
                case 2: goto L1;
                case 1: goto L2;
            }
            goto L3;
            L0: ;
            t1 = "Gold";
            goto L4;
            goto L3;
            L1: ;
            t1 = "Silver";
            goto L4;
            goto L3;
            L2: ;
            t1 = "Bronze";
            goto L4;
            goto L3;
            L3: ;
            t1 = "None";
            goto L4;
            L4: ;
            return t1;
        }
    }

    public static int F_earncoins(int v0_n, int v1_medal)
    {
        unchecked
        {
            T_cargo v2_c = default;
            T_cargo t3 = default;
            int t4 = default;
            int t5 = default;
            v2_c = default(T_cargo);
            t5 = default(int);
            P.g_earncargo = 0;
            B.Statement = 1732;
            t3 = B.First<T_cargo>(P.l_cargo);
            v2_c = t3;
            if ((object)t3 == null) goto L0;
            L1: ;
            B.Statement = 1733;
            if (!(B.Live<T_cargo>(v2_c).f_lost == 0)) goto L2;
            B.Statement = 1734;
            if (!(B.Live<T_cargo>(v2_c).f_kind == 3)) goto L3;
            P.g_earncargo = P.g_earncargo + 25;
            goto L4;
            L3: ;
            P.g_earncargo = P.g_earncargo + 10;
            L4: ;
            L2: ;
            B.Statement = 1737;
            t3 = B.EachNext<T_cargo>(v2_c);
            v2_c = t3;
            if ((object)t3 != null) goto L1;
            L0: ;
            P.g_earnpickup = P.g_coinsgot;
            B.Statement = 1739;
            P.g_earnmedal = B.At(P.F_medalbonus(v1_medal), 1739) - P.F_medalbonus(P.a_bestmedal[v0_n]);
            if (!(P.g_earnmedal < 0)) goto L5;
            P.g_earnmedal = 0;
            L5: ;
            t5 = P.g_earncargo + P.g_earnpickup + P.g_earnmedal;
            goto L6;
            L6: ;
            return t5;
        }
    }

    public static int F_medalbonus(int v0_m)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            switch (v0_m)
            {
                case 3: goto L0;
                case 2: goto L1;
                case 1: goto L2;
            }
            goto L3;
            L0: ;
            t1 = 50;
            goto L4;
            goto L3;
            L1: ;
            t1 = 25;
            goto L4;
            goto L3;
            L2: ;
            t1 = 10;
            goto L4;
            goto L3;
            L3: ;
            t1 = 0;
            goto L4;
            L4: ;
            return t1;
        }
    }

    public static float F_bottarget(float v0_x)
    {
        unchecked
        {
            int v1_i = default;
            float t2 = default;
            v1_i = default(int);
            t2 = default(float);
            v1_i = 0;
            goto L0;
            L1: ;
            B.Statement = 1749;
            if (!(((!(v0_x < P.a_zonex0[v1_i]) ? 1 : 0) & (v0_x < P.a_zonex1[v1_i] ? 1 : 0)) != 0)) goto L2;
            B.Statement = 1750;
            t2 = P.a_zonespeed[v1_i];
            goto L3;
            L2: ;
            v1_i = v1_i + 1;
            L0: ;
            if (!(v1_i > P.g_zonen - 1)) goto L1;
            t2 = P.g_botdefaultspeed;
            goto L3;
            L3: ;
            return t2;
        }
    }

    public static int F_botboostat(float v0_x)
    {
        unchecked
        {
            int v1_i = default;
            int t2 = default;
            v1_i = default(int);
            t2 = default(int);
            v1_i = 0;
            goto L0;
            L1: ;
            B.Statement = 1754;
            if (!(((!(v0_x < P.a_zonex0[v1_i]) ? 1 : 0) & (v0_x < P.a_zonex1[v1_i] ? 1 : 0)) != 0)) goto L2;
            B.Statement = 1755;
            t2 = P.a_zoneboost[v1_i];
            goto L3;
            L2: ;
            v1_i = v1_i + 1;
            L0: ;
            if (!(v1_i > P.g_zonen - 1)) goto L1;
            t2 = 0;
            goto L3;
            L3: ;
            return t2;
        }
    }

    public static int F_botinput()
    {
        unchecked
        {
            float v0_bx = default;
            float v1_sl = default;
            float t2 = default;
            float t3 = default;
            int t4 = default;
            float v5_x = default;
            float v6_v = default;
            float v7_a = default;
            float v8_target = default;
            float t9 = default;
            float v10_ax = default;
            float v11_slope = default;
            float t12 = default;
            int t13 = default;
            float t14 = default;
            float v15_pa = default;
            int t16 = default;
            v0_bx = default(float);
            v1_sl = default(float);
            t4 = default(int);
            v5_x = default(float);
            v6_v = default(float);
            v7_a = default(float);
            v8_target = default(float);
            v10_ax = default(float);
            v11_slope = default(float);
            v15_pa = default(float);
            P.g_inright = 0;
            P.g_inleft = 0;
            P.g_inboost = 0;
            if (!(P.g_benchmode != 0)) goto L0;
            B.Statement = 1762;
            v0_bx = global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, P.g_cartfloor);
            B.Statement = 1763;
            v1_sl = global::Bolt.Blitz.MathCommands.ATan2(B.At(P.F_groundyat(v0_bx + 40f), 1763) - B.At(P.F_groundyat(v0_bx - 40f), 1763), 80f);
            B.Statement = 1764;
            if (!P.Seq(t3 = v1_sl - 8f, !(global::Bolt.Blitz.BodyCommands.BodyAngle(B.Runtime, P.g_cartfloor) <= t3))) goto L1;
            P.g_inright = 1;
            L1: ;
            t4 = default(int);
            goto L2;
            L0: ;
            B.Statement = 1767;
            v5_x = global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, P.g_cartfloor);
            B.Statement = 1768;
            v6_v = P.F_cartspeed();
            B.Statement = 1769;
            v7_a = global::Bolt.Blitz.BodyCommands.BodyAngle(B.Runtime, P.g_cartfloor);
            B.Statement = 1770;
            v8_target = P.F_bottarget(v5_x);
            if (!(P.g_cartairframes > 6)) goto L3;
            B.Statement = 1772;
            v10_ax = P.Seq(t9 = P.F_max(60f, v6_v * 0.4f), v5_x + t9);
            B.Statement = 1773;
            v11_slope = global::Bolt.Blitz.MathCommands.ATan2(B.At(P.F_groundyat(v10_ax + 40f), 1773) - B.At(P.F_groundyat(v10_ax - 40f), 1773), 80f);
            B.Statement = 1774;
            if (!(P.Seq(t13 = !(B.Abs(B.At(P.F_groundyat(v10_ax + 40f), 1774) - B.At(P.F_groundyat(v10_ax - 40f), 1774)) <= 150f) ? 1 : 0, P.Seq(t12 = global::Bolt.Blitz.BodyCommands.BodyY(B.Runtime, P.g_cartfloor) + 400f, !(P.F_groundyat(v10_ax) <= t12) ? 1 : 0) | t13) != 0)) goto L4;
            v11_slope = 6f;
            L4: ;
            if (!!(v11_slope <= 35f)) goto L5;
            v11_slope = 35f;
            L5: ;
            if (!(v11_slope < -35f)) goto L6;
            v11_slope = -35f;
            L6: ;
            B.Statement = 1780;
            v15_pa = P.Seq(t14 = global::Bolt.Blitz.BodyCommands.BodySpin(B.Runtime, P.g_cartfloor) * 0.3f, v7_a + t14);
            if (!(v15_pa < v11_slope - 4f)) goto L7;
            P.g_inleft = 1;
            L7: ;
            if (!!(v15_pa <= v11_slope + 4f)) goto L8;
            P.g_inright = 1;
            L8: ;
            t4 = default(int);
            goto L2;
            L3: ;
            if (!(v6_v < v8_target - 15f)) goto L9;
            P.g_inright = 1;
            L9: ;
            if (!!(v6_v <= v8_target + 50f)) goto L10;
            P.g_inleft = 1;
            L10: ;
            if (!(v7_a < -38f)) goto L11;
            P.g_inright = 0;
            L11: ;
            B.Statement = 1792;
            if (!((P.Seq(t16 = v6_v < v8_target + 80f ? 1 : 0, P.F_botboostat(v5_x) & t16) & (!(v7_a <= -30f) ? 1 : 0)) != 0)) goto L12;
            P.g_inboost = 1;
            L12: ;
            L2: ;
            return t4;
        }
    }

    public static int F_upgradebench()
    {
        unchecked
        {
            int v0_kind = default;
            int v1_u = default;
            int v2_f = default;
            int v3_landed = default;
            float v4_rebound = default;
            int t5 = default;
            int t6 = default;
            float v7_jolt = default;
            int v8_dragf = default;
            float v9_vend = default;
            float v10_top = default;
            float v11_x = default;
            string v12_nm = default;
            string t13 = default;
            float t14 = default;
            int t15 = default;
            v0_kind = default(int);
            v1_u = default(int);
            v2_f = default(int);
            v3_landed = default(int);
            v4_rebound = default(float);
            v7_jolt = default(float);
            v8_dragf = default(int);
            v9_vend = default(float);
            v10_top = default(float);
            v11_x = default(float);
            v12_nm = "";
            t15 = default(int);
            v0_kind = 1;
            goto L0;
            L1: ;
            v1_u = 0;
            goto L2;
            L3: ;
            P.g_upwheels = 0;
            P.g_upsprings = 0;
            P.g_upengine = 0;
            switch (v0_kind)
            {
                case 1: goto L4;
                case 2: goto L5;
                case 3: goto L6;
            }
            goto L7;
            L4: ;
            P.g_upengine = v1_u;
            goto L7;
            L5: ;
            P.g_upwheels = v1_u;
            goto L7;
            L6: ;
            P.g_upsprings = v1_u;
            goto L7;
            L7: ;
            P.g_benchdrop = 50;
            B.Statement = 1806;
            P.F_startlevel(99);
            P.g_benchdrop = 0;
            v3_landed = 0;
            v4_rebound = 0f;
            v2_f = 1;
            goto L8;
            L9: ;
            B.Statement = 1812;
            P.F_playstep(0);
            B.Statement = 1813;
            if (!(P.Seq(t5 = global::Bolt.Blitz.BodyCommands.BodyVelocityY(B.Runtime, P.g_cartfloor) < 0f ? 1 : 0, (v3_landed == 0 ? 1 : 0) & t5) != 0)) goto L10;
            v3_landed = 1;
            L10: ;
            B.Statement = 1815;
            if (!(P.Seq(t6 = !(-global::Bolt.Blitz.BodyCommands.BodyVelocityY(B.Runtime, P.g_cartfloor) <= v4_rebound) ? 1 : 0, v3_landed & t6) != 0)) goto L11;
            B.Statement = 1816;
            v4_rebound = -global::Bolt.Blitz.BodyCommands.BodyVelocityY(B.Runtime, P.g_cartfloor);
            L11: ;
            v2_f = v2_f + 1;
            L8: ;
            if (!(v2_f > 240)) goto L9;
            v7_jolt = P.g_maxglassdv;
            B.Statement = 1819;
            P.F_endlevel();
            B.Statement = 1820;
            P.F_startlevel(99);
            P.g_benchmode = 1;
            v8_dragf = 0;
            v9_vend = 0f;
            v10_top = 0f;
            v2_f = 1;
            goto L12;
            L13: ;
            B.Statement = 1826;
            P.F_playstep(1);
            B.Statement = 1827;
            v11_x = global::Bolt.Blitz.BodyCommands.BodyX(B.Runtime, P.g_cartfloor);
            if (!(((v8_dragf == 0 ? 1 : 0) & (!(v11_x < 1500f) ? 1 : 0)) != 0)) goto L14;
            v8_dragf = v2_f;
            B.Statement = 1830;
            v9_vend = P.F_cartspeed();
            L14: ;
            if (!!(v11_x <= v10_top)) goto L15;
            v10_top = v11_x;
            L15: ;
            if (!(P.g_playresult != 0)) goto L16;
            goto L17;
            L16: ;
            v2_f = v2_f + 1;
            L12: ;
            if (!(v2_f > 840)) goto L13;
            L17: ;
            P.g_benchmode = 0;
            switch (v0_kind)
            {
                case 1: goto L18;
                case 2: goto L19;
                case 3: goto L20;
            }
            goto L21;
            L18: ;
            v12_nm = "engine";
            goto L21;
            L19: ;
            v12_nm = "wheels";
            goto L21;
            L20: ;
            v12_nm = "suspension";
            goto L21;
            L21: ;
            B.Statement = 1842;
            global::Bolt.Blitz.ConsoleCommands.Print(B.Runtime, "upgrade " + v12_nm + " " + global::Bolt.Blitz.BlitzConvert.ToString(v1_u) + ": drag " + B.At(P.F_formattime((float)v8_dragf / 60f), 1842) + ", speed " + global::Bolt.Blitz.BlitzConvert.ToString(global::Bolt.Blitz.BlitzConvert.ToInt(v9_vend)) + ", climbs " + global::Bolt.Blitz.BlitzConvert.ToString(global::Bolt.Blitz.BlitzConvert.ToInt(B.At(P.F_clamp(v10_top - 1700f, 0f, 1200f), 1842))) + " px of 1200, drop: glass jolt " + global::Bolt.Blitz.BlitzConvert.ToString(global::Bolt.Blitz.BlitzConvert.ToInt(v7_jolt)) + ", rebound " + global::Bolt.Blitz.BlitzConvert.ToString(global::Bolt.Blitz.BlitzConvert.ToInt(v4_rebound)));
            B.Statement = 1843;
            P.F_endlevel();
            v1_u = v1_u + 1;
            L2: ;
            if (!(v1_u > 3)) goto L3;
            v0_kind = v0_kind + 1;
            L0: ;
            if (!(v0_kind > 3)) goto L1;
            P.g_upwheels = 0;
            P.g_upsprings = 0;
            P.g_upengine = 0;
            return t15;
        }
    }

    public static string F_leveltitle(int v0_n)
    {
        unchecked
        {
            string t1 = default;
            t1 = "";
            switch (v0_n)
            {
                case 1: goto L0;
                case 2: goto L1;
                case 3: goto L2;
                case 4: goto L3;
                case 5: goto L4;
                case 6: goto L5;
                case 7: goto L6;
                case 8: goto L7;
            }
            goto L8;
            L0: ;
            t1 = "Gentle Hills";
            goto L9;
            goto L8;
            L1: ;
            t1 = "Hop and Skip";
            goto L9;
            goto L8;
            L2: ;
            t1 = "Old Plank Bridge";
            goto L9;
            goto L8;
            L3: ;
            t1 = "The See-saw";
            goto L9;
            goto L8;
            L4: ;
            t1 = "Log Slide";
            goto L9;
            goto L8;
            L5: ;
            t1 = "Goat Pass";
            goto L9;
            goto L8;
            L6: ;
            t1 = "Night Run";
            goto L9;
            goto L8;
            L7: ;
            t1 = "The Long Haul";
            goto L9;
            goto L8;
            L8: ;
            t1 = "Level " + global::Bolt.Blitz.BlitzConvert.ToString(v0_n);
            goto L9;
            L9: ;
            return t1;
        }
    }

    public static int F_buildlevel(int v0_n)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            B.Statement = 1859;
            P.g_lvlname = P.F_leveltitle(v0_n);
            B.Statement = 1860;
            P.F_beginground(0f, 500f);
            switch (v0_n)
            {
                case 1: goto L0;
                case 2: goto L1;
                case 3: goto L2;
                case 4: goto L3;
                case 5: goto L4;
                case 6: goto L5;
                case 7: goto L6;
                case 99: goto L7;
            }
            B.Statement = 1870;
            P.F_level8();
            goto L8;
            L0: ;
            B.Statement = 1862;
            P.F_level1();
            goto L8;
            L1: ;
            B.Statement = 1863;
            P.F_level2();
            goto L8;
            L2: ;
            B.Statement = 1864;
            P.F_level3();
            goto L8;
            L3: ;
            B.Statement = 1865;
            P.F_level4();
            goto L8;
            L4: ;
            B.Statement = 1866;
            P.F_level5();
            goto L8;
            L5: ;
            B.Statement = 1867;
            P.F_level6();
            goto L8;
            L6: ;
            B.Statement = 1868;
            P.F_level7();
            goto L8;
            L7: ;
            B.Statement = 1869;
            P.F_levelbench();
            goto L8;
            L8: ;
            return t1;
        }
    }

    public static int F_level1()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            P.g_lvlhint = "Right / D: drive.  Left / A: brake and reverse.  Keep the crates in the cart!";
            B.Statement = 1872;
            P.F_setcargo(1, 1, 1, 0, 0, 0);
            P.g_lvlgoldtime = 16f;
            P.g_lvlsilvertime = 22f;
            B.Statement = 1875;
            P.F_addflat(500f);
            B.Statement = 1876;
            P.F_addcoins(250f, 5, 60f, 40f);
            B.Statement = 1877;
            P.F_addcoins(100f, 8, 80f, 45f);
            B.Statement = 1878;
            P.F_addhills(1400f, 60f, 700f);
            B.Statement = 1879;
            P.F_addflat(200f);
            B.Statement = 1880;
            P.F_addcoins(100f, 10, 100f, 45f);
            B.Statement = 1881;
            P.F_addhills(1600f, 90f, 800f);
            B.Statement = 1882;
            P.F_addflat(300f);
            B.Statement = 1883;
            P.F_addfinish();
            return t0;
        }
    }

    public static int F_level2()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            P.g_lvlhint = "In the air, Right lifts the nose and Left lowers it. Land on both wheels!";
            B.Statement = 1885;
            P.F_setcargo(1, 1, 2, 0, 0, 0);
            P.g_lvlgoldtime = 18f;
            P.g_lvlsilvertime = 25f;
            B.Statement = 1888;
            P.F_addflat(600f);
            B.Statement = 1889;
            P.F_addcoins(100f, 4, 80f, 40f);
            B.Statement = 1890;
            P.F_addhills(800f, 50f, 800f);
            B.Statement = 1891;
            P.F_addcoinarc(300f, 5, 320f, 80f);
            B.Statement = 1892;
            P.F_addjump(420f, 70f, 170f, 60f, 320f);
            B.Statement = 1893;
            P.F_addflat(500f);
            B.Statement = 1894;
            P.F_addcoins(100f, 4, 80f, 45f);
            B.Statement = 1895;
            P.F_addhills(900f, 70f, 900f);
            B.Statement = 1896;
            P.F_addcoinarc(300f, 6, 380f, 90f);
            B.Statement = 1897;
            P.F_addjump(440f, 80f, 230f, 70f, 360f);
            B.Statement = 1898;
            P.F_addflat(400f);
            B.Statement = 1899;
            P.F_addcoinarc(280f, 6, 360f, 90f);
            B.Statement = 1900;
            P.F_addjump(400f, 60f, 200f, 50f, 300f);
            B.Statement = 1901;
            P.F_addflat(600f);
            B.Statement = 1902;
            P.F_addfinish();
            return t0;
        }
    }

    public static int F_level3()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            P.g_lvlhint = "The old bridge sags. Take it slowly or the glass box will break.";
            B.Statement = 1904;
            P.F_setcargo(1, 2, 3, 0, 0, 0);
            P.g_lvlgoldtime = 22f;
            P.g_lvlsilvertime = 31f;
            B.Statement = 1907;
            P.F_addflat(600f);
            B.Statement = 1908;
            P.F_addcoins(100f, 6, 80f, 40f);
            B.Statement = 1909;
            P.F_addhills(1000f, 60f, 1000f);
            B.Statement = 1910;
            P.F_botzone(900f, 220f, 0);
            B.Statement = 1911;
            P.F_addflat(300f);
            B.Statement = 1912;
            P.F_addcoins(300f, 6, 70f, 40f);
            B.Statement = 1913;
            P.F_addbridge(500f, 40f, 0);
            B.Statement = 1914;
            P.F_addflat(400f);
            B.Statement = 1915;
            P.F_addcoins(100f, 8, 80f, 45f);
            B.Statement = 1916;
            P.F_addhills(900f, 70f, 900f);
            B.Statement = 1917;
            P.F_botzone(800f, 220f, 0);
            B.Statement = 1918;
            P.F_addflat(200f);
            B.Statement = 1919;
            P.F_addcoins(260f, 8, 70f, 40f);
            B.Statement = 1920;
            P.F_addbridge(800f, 60f, 0);
            B.Statement = 1921;
            P.F_addflat(500f);
            B.Statement = 1922;
            P.F_addfinish();
            return t0;
        }
    }

    public static int F_level4()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            P.g_lvlhint = "Drive up the see-saw; it tips over as you cross.";
            B.Statement = 1924;
            P.F_setcargo(1, 1, 2, 3, 0, 0);
            P.g_lvlgoldtime = 22f;
            P.g_lvlsilvertime = 31f;
            B.Statement = 1927;
            P.F_addflat(600f);
            B.Statement = 1928;
            P.F_addcoins(100f, 4, 80f, 40f);
            B.Statement = 1929;
            P.F_addhills(800f, 50f, 800f);
            B.Statement = 1930;
            P.F_botzone(700f, 230f, 0);
            B.Statement = 1931;
            P.F_addflat(300f);
            B.Statement = 1932;
            P.F_addcoins(60f, 5, 70f, 110f);
            B.Statement = 1933;
            P.F_addseesaw(0);
            B.Statement = 1934;
            P.F_addflat(500f);
            B.Statement = 1935;
            P.F_addcoins(100f, 4, 80f, 40f);
            B.Statement = 1936;
            P.F_addhills(700f, 60f, 700f);
            B.Statement = 1937;
            P.F_botzone(560f, 230f, 0);
            B.Statement = 1938;
            P.F_addflat(300f);
            B.Statement = 1939;
            P.F_addcoins(80f, 5, 60f, 110f);
            B.Statement = 1940;
            P.F_addseesaw(0);
            B.Statement = 1941;
            P.F_addflat(150f);
            B.Statement = 1942;
            P.F_addcoinarc(100f, 5, 300f, 80f);
            B.Statement = 1943;
            P.F_addjump(400f, 60f, 160f, 60f, 300f);
            B.Statement = 1944;
            P.F_addflat(600f);
            B.Statement = 1945;
            P.F_addfinish();
            return t0;
        }
    }

    public static int F_level5()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            P.g_lvlhint = "Logs! Up / W gives a short boost. Brake and let them pass, or drive over the ones lying still.";
            B.Statement = 1947;
            P.F_setcargo(1, 2, 2, 0, 0, 0);
            P.g_lvlgoldtime = 25f;
            P.g_lvlsilvertime = 35f;
            B.Statement = 1950;
            P.F_addflat(600f);
            B.Statement = 1951;
            P.F_addcoins(100f, 5, 80f, 40f);
            B.Statement = 1952;
            P.F_addlyinglogs(2, 260f, 0);
            B.Statement = 1953;
            P.F_addflat(700f);
            B.Statement = 1954;
            P.F_addlogs(2, 700f, 500f);
            B.Statement = 1955;
            P.F_addcoins(300f, 6, 80f, 45f);
            B.Statement = 1956;
            P.F_addslope(1000f, -220f);
            B.Statement = 1957;
            P.F_addflat(400f);
            B.Statement = 1958;
            P.F_addcoins(100f, 5, 80f, 40f);
            B.Statement = 1959;
            P.F_addhills(900f, 60f, 900f);
            B.Statement = 1960;
            P.F_addlogs(3, 600f, 500f);
            B.Statement = 1961;
            P.F_addcoins(300f, 6, 80f, 45f);
            B.Statement = 1962;
            P.F_addslope(900f, -200f);
            B.Statement = 1963;
            P.F_addflat(300f);
            B.Statement = 1964;
            P.F_addslope(700f, 300f);
            B.Statement = 1965;
            P.F_addflat(400f);
            B.Statement = 1966;
            P.F_addfinish();
            return t0;
        }
    }

    public static int F_level6()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            P.g_lvlhint = "Steep! Lean forward in the air on the drops, and brake going down.";
            B.Statement = 1968;
            P.F_setcargo(1, 3, 2, 1, 0, 0);
            P.g_lvlgoldtime = 22f;
            P.g_lvlsilvertime = 31f;
            B.Statement = 1971;
            P.F_addflat(600f);
            B.Statement = 1972;
            P.F_addcoins(100f, 5, 80f, 40f);
            B.Statement = 1973;
            P.F_botzone(800f, 300f, 0);
            B.Statement = 1974;
            P.F_addcoins(300f, 7, 80f, 45f);
            B.Statement = 1975;
            P.F_addslope(700f, -280f);
            B.Statement = 1976;
            P.F_addflat(200f);
            B.Statement = 1977;
            P.F_botzone(800f, 260f, 0);
            B.Statement = 1978;
            P.F_addslope(500f, 250f);
            B.Statement = 1979;
            P.F_addflat(300f);
            B.Statement = 1980;
            P.F_botzone(900f, 320f, 0);
            B.Statement = 1981;
            P.F_addcoins(300f, 8, 80f, 45f);
            B.Statement = 1982;
            P.F_addslope(800f, -290f);
            B.Statement = 1983;
            P.F_addflat(300f);
            B.Statement = 1984;
            P.F_botzone(1500f, 240f, 0);
            B.Statement = 1985;
            P.F_addslope(600f, 290f);
            B.Statement = 1986;
            P.F_addhills(900f, 80f, 450f);
            B.Statement = 1987;
            P.F_addflat(400f);
            B.Statement = 1988;
            P.F_addfinish();
            return t0;
        }
    }

    public static int F_level7()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            P.g_lvlnight = 1;
            P.g_lvlsky = 2;
            P.g_lvlhint = "Night run. Watch the road in the headlight.";
            B.Statement = 1992;
            P.F_setcargo(1, 2, 3, 0, 0, 0);
            P.g_lvlgoldtime = 21f;
            P.g_lvlsilvertime = 29f;
            B.Statement = 1995;
            P.F_addflat(600f);
            B.Statement = 1996;
            P.F_addcoins(100f, 5, 80f, 40f);
            B.Statement = 1997;
            P.F_addhills(900f, 60f, 900f);
            B.Statement = 1998;
            P.F_addcoinarc(300f, 5, 320f, 80f);
            B.Statement = 1999;
            P.F_addjump(420f, 70f, 170f, 60f, 320f);
            B.Statement = 2000;
            P.F_addflat(400f);
            B.Statement = 2001;
            P.F_botzone(900f, 220f, 0);
            B.Statement = 2002;
            P.F_addflat(200f);
            B.Statement = 2003;
            P.F_addcoins(200f, 6, 70f, 40f);
            B.Statement = 2004;
            P.F_addbridge(560f, 40f, 1);
            B.Statement = 2005;
            P.F_addflat(400f);
            B.Statement = 2006;
            P.F_addlyinglogs(2, 300f, 1);
            B.Statement = 2007;
            P.F_addflat(700f);
            B.Statement = 2008;
            P.F_addcoins(100f, 8, 80f, 45f);
            B.Statement = 2009;
            P.F_addhills(900f, 80f, 450f);
            B.Statement = 2010;
            P.F_addflat(400f);
            B.Statement = 2011;
            P.F_addfinish();
            return t0;
        }
    }

    public static int F_level8()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            P.g_lvlsky = 1;
            P.g_lvlhint = "The long haul: everything you have learned.";
            B.Statement = 2014;
            P.F_setcargo(1, 3, 2, 1, 0, 0);
            P.g_lvlgoldtime = 41f;
            P.g_lvlsilvertime = 57f;
            B.Statement = 2017;
            P.F_botzone(250f, 150f, 0);
            B.Statement = 2018;
            P.F_addflat(600f);
            B.Statement = 2019;
            P.F_addcoins(100f, 5, 80f, 40f);
            B.Statement = 2020;
            P.F_botzone(1200f, 280f, 0);
            B.Statement = 2021;
            P.F_addhills(1200f, 50f, 600f);
            B.Statement = 2022;
            P.F_addflat(300f);
            B.Statement = 2023;
            P.F_botzone(900f, 400f, 1);
            B.Statement = 2024;
            P.F_addcoinarc(300f, 5, 320f, 70f);
            B.Statement = 2025;
            P.F_addjump(420f, 60f, 170f, 60f, 320f);
            B.Statement = 2026;
            P.F_addflat(300f);
            B.Statement = 2027;
            P.F_botzone(900f, 220f, 0);
            B.Statement = 2028;
            P.F_addflat(200f);
            B.Statement = 2029;
            P.F_addcoins(300f, 5, 70f, 40f);
            B.Statement = 2030;
            P.F_addbridge(600f, 50f, 0);
            B.Statement = 2031;
            P.F_botzone(1100f, 210f, 0);
            B.Statement = 2032;
            P.F_addflat(400f);
            B.Statement = 2033;
            P.F_addflat(200f);
            B.Statement = 2034;
            P.F_addcoins(60f, 5, 70f, 110f);
            B.Statement = 2035;
            P.F_addseesaw(0);
            B.Statement = 2036;
            P.F_addflat(400f);
            B.Statement = 2037;
            P.F_addlyinglogs(2, 280f, 0);
            B.Statement = 2038;
            P.F_addflat(500f);
            B.Statement = 2039;
            P.F_addlogs(2, 600f, 500f);
            B.Statement = 2040;
            P.F_addcoins(300f, 6, 80f, 45f);
            B.Statement = 2041;
            P.F_addslope(800f, -220f);
            B.Statement = 2042;
            P.F_addflat(300f);
            B.Statement = 2043;
            P.F_botzone(1500f, 240f, 0);
            B.Statement = 2044;
            P.F_addslope(600f, 300f);
            B.Statement = 2045;
            P.F_addhills(900f, 80f, 450f);
            B.Statement = 2046;
            P.F_addcoinarc(300f, 5, 380f, 90f);
            B.Statement = 2047;
            P.F_addjump(440f, 80f, 230f, 70f, 360f);
            B.Statement = 2048;
            P.F_addflat(600f);
            B.Statement = 2049;
            P.F_addfinish();
            return t0;
        }
    }

    public static int F_levelbench()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            B.Statement = 2050;
            P.F_setcargo(1, 1, 3, 0, 0, 0);
            B.Statement = 2051;
            P.F_addflat(1700f);
            B.Statement = 2052;
            P.F_addslope(1200f, -760f);
            B.Statement = 2053;
            P.F_addflat(400f);
            B.Statement = 2054;
            P.F_addfinish();
            return t0;
        }
    }

    public static int F_winw(int v0_i)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            switch (v0_i)
            {
                case 0: goto L0;
                case 2: goto L1;
                case 3: goto L2;
            }
            goto L3;
            L0: ;
            t1 = 1024;
            goto L4;
            goto L3;
            L1: ;
            t1 = 1600;
            goto L4;
            goto L3;
            L2: ;
            t1 = 1920;
            goto L4;
            goto L3;
            L3: ;
            t1 = 1280;
            goto L4;
            L4: ;
            return t1;
        }
    }

    public static int F_winh(int v0_i)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            switch (v0_i)
            {
                case 0: goto L0;
                case 2: goto L1;
                case 3: goto L2;
            }
            goto L3;
            L0: ;
            t1 = 576;
            goto L4;
            goto L3;
            L1: ;
            t1 = 900;
            goto L4;
            goto L3;
            L2: ;
            t1 = 1080;
            goto L4;
            goto L3;
            L3: ;
            t1 = 720;
            goto L4;
            L4: ;
            return t1;
        }
    }

    public static int F_saveenabled()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            if (!((P.g_autotest | P.g_nosave) != 0)) goto L0;
            t0 = 0;
            goto L1;
            L0: ;
            t0 = 1;
            goto L1;
            L1: ;
            return t0;
        }
    }

    public static int F_clampi(int v0_v, int v1_lo, int v2_hi)
    {
        unchecked
        {
            int t3 = default;
            t3 = default(int);
            if (!(v0_v < v1_lo)) goto L0;
            t3 = v1_lo;
            goto L1;
            L0: ;
            if (!(v0_v > v2_hi)) goto L2;
            t3 = v2_hi;
            goto L1;
            L2: ;
            t3 = v0_v;
            goto L1;
            L1: ;
            return t3;
        }
    }

    public static float F_clampf(float v0_v, float v1_lo, float v2_hi)
    {
        unchecked
        {
            float t3 = default;
            t3 = default(float);
            if (!(v0_v < v1_lo)) goto L0;
            t3 = v1_lo;
            goto L1;
            L0: ;
            if (!!(v0_v <= v2_hi)) goto L2;
            t3 = v2_hi;
            goto L1;
            L2: ;
            t3 = v0_v;
            goto L1;
            L1: ;
            return t3;
        }
    }

    public static string F_cfgkey(string v0_l)
    {
        unchecked
        {
            int v1_p = default;
            string t2 = default;
            v1_p = default(int);
            t2 = "";
            B.Statement = 2078;
            v1_p = global::Bolt.Blitz.StringCommands.Instr(v0_l, "=", 1);
            if (!(v1_p == 0)) goto L0;
            t2 = "";
            goto L1;
            L0: ;
            B.Statement = 2081;
            t2 = global::Bolt.Blitz.StringCommands.Lower(global::Bolt.Blitz.StringCommands.Trim(global::Bolt.Blitz.StringCommands.Left(v0_l, v1_p - 1)));
            goto L1;
            L1: ;
            return t2;
        }
    }

    public static string F_cfgval(string v0_l)
    {
        unchecked
        {
            int v1_p = default;
            string t2 = default;
            v1_p = default(int);
            t2 = "";
            B.Statement = 2082;
            v1_p = global::Bolt.Blitz.StringCommands.Instr(v0_l, "=", 1);
            if (!(v1_p == 0)) goto L0;
            t2 = "";
            goto L1;
            L0: ;
            B.Statement = 2085;
            t2 = global::Bolt.Blitz.StringCommands.Trim(global::Bolt.Blitz.StringCommands.Mid(v0_l, v1_p + 1, -1));
            goto L1;
            L1: ;
            return t2;
        }
    }

    public static int F_loadsettings()
    {
        unchecked
        {
            int t0 = default;
            int v1_f = default;
            string v2_l = default;
            string v3_k = default;
            string v4_v = default;
            string t5 = default;
            t0 = default(int);
            v1_f = default(int);
            v2_l = "";
            v3_k = "";
            v4_v = "";
            B.Statement = 2086;
            if (!(P.F_saveenabled() == 0)) goto L0;
            t0 = default(int);
            goto L1;
            L0: ;
            B.Statement = 2088;
            if (!(global::Bolt.Blitz.FileCommands.FileType(B.Runtime, "settings.cfg") != 1)) goto L2;
            t0 = default(int);
            goto L1;
            L2: ;
            B.Statement = 2090;
            v1_f = global::Bolt.Blitz.FileCommands.ReadFile(B.Runtime, "settings.cfg");
            if (!(v1_f == 0)) goto L3;
            t0 = default(int);
            goto L1;
            L3: ;
            L4: ;
            B.Statement = 2094;
            if (!(global::Bolt.Blitz.StreamCommands.Eof(B.Runtime, v1_f) != 0)) goto L5;
            goto L6;
            L5: ;
            B.Statement = 2096;
            v2_l = global::Bolt.Blitz.StreamCommands.ReadLine(B.Runtime, v1_f);
            B.Statement = 2097;
            v3_k = P.F_cfgkey(v2_l);
            B.Statement = 2098;
            v4_v = P.F_cfgval(v2_l);
            t5 = v3_k;
            if (t5 == "music") goto L7;
            if (t5 == "sound") goto L8;
            if (t5 == "window") goto L9;
            goto L10;
            L7: ;
            B.Statement = 2100;
            P.g_musicvol = P.F_clampf(global::Bolt.Blitz.BlitzConvert.ToFloat(v4_v), 0f, 1f);
            goto L10;
            L8: ;
            B.Statement = 2101;
            P.g_sfxvol = P.F_clampf(global::Bolt.Blitz.BlitzConvert.ToFloat(v4_v), 0f, 1f);
            goto L10;
            L9: ;
            B.Statement = 2102;
            P.g_winsize = P.F_clampi(global::Bolt.Blitz.BlitzConvert.ToInt(v4_v), 0, 3);
            goto L10;
            L10: ;
            goto L4;
            L6: ;
            B.Statement = 2103;
            global::Bolt.Blitz.FileCommands.CloseFile(B.Runtime, v1_f);
            L1: ;
            return t0;
        }
    }

    public static int F_savesettings()
    {
        unchecked
        {
            int t0 = default;
            int v1_f = default;
            t0 = default(int);
            v1_f = default(int);
            B.Statement = 2104;
            if (!(P.F_saveenabled() == 0)) goto L0;
            t0 = default(int);
            goto L1;
            L0: ;
            B.Statement = 2106;
            v1_f = global::Bolt.Blitz.FileCommands.WriteFile(B.Runtime, "settings.cfg");
            if (!(v1_f == 0)) goto L2;
            t0 = default(int);
            goto L1;
            L2: ;
            B.Statement = 2109;
            global::Bolt.Blitz.StreamCommands.WriteLine(B.Runtime, v1_f, "music=" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_musicvol));
            B.Statement = 2110;
            global::Bolt.Blitz.StreamCommands.WriteLine(B.Runtime, v1_f, "sound=" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_sfxvol));
            B.Statement = 2111;
            global::Bolt.Blitz.StreamCommands.WriteLine(B.Runtime, v1_f, "window=" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_winsize));
            B.Statement = 2112;
            global::Bolt.Blitz.FileCommands.CloseFile(B.Runtime, v1_f);
            L1: ;
            return t0;
        }
    }

    public static int F_loadprogress()
    {
        unchecked
        {
            int t0 = default;
            int v1_f = default;
            string v2_l = default;
            string v3_k = default;
            string v4_v = default;
            string t5 = default;
            int v6_n = default;
            int t7 = default;
            int t8 = default;
            float t9 = default;
            float t10 = default;
            int t11 = default;
            t0 = default(int);
            v1_f = default(int);
            v2_l = "";
            v3_k = "";
            v4_v = "";
            v6_n = default(int);
            B.Statement = 2113;
            if (!(P.F_saveenabled() == 0)) goto L0;
            t0 = default(int);
            goto L1;
            L0: ;
            B.Statement = 2115;
            if (!(global::Bolt.Blitz.FileCommands.FileType(B.Runtime, "progress.cfg") != 1)) goto L2;
            t0 = default(int);
            goto L1;
            L2: ;
            B.Statement = 2117;
            v1_f = global::Bolt.Blitz.FileCommands.ReadFile(B.Runtime, "progress.cfg");
            if (!(v1_f == 0)) goto L3;
            t0 = default(int);
            goto L1;
            L3: ;
            L4: ;
            B.Statement = 2121;
            if (!(global::Bolt.Blitz.StreamCommands.Eof(B.Runtime, v1_f) != 0)) goto L5;
            goto L6;
            L5: ;
            B.Statement = 2123;
            v2_l = global::Bolt.Blitz.StreamCommands.ReadLine(B.Runtime, v1_f);
            B.Statement = 2124;
            v3_k = P.F_cfgkey(v2_l);
            B.Statement = 2125;
            v4_v = P.F_cfgval(v2_l);
            t5 = v3_k;
            if (t5 == "unlocked") goto L7;
            if (t5 == "finished") goto L8;
            if (t5 == "coins") goto L9;
            if (t5 == "earned") goto L10;
            if (t5 == "wheels") goto L11;
            if (t5 == "springs") goto L12;
            if (t5 == "engine") goto L13;
            B.Statement = 2134;
            if (!(global::Bolt.Blitz.StringCommands.Left(v3_k, 5) == "medal")) goto L14;
            B.Statement = 2135;
            v6_n = global::Bolt.Blitz.BlitzConvert.ToInt(global::Bolt.Blitz.StringCommands.Mid(v3_k, 6, -1));
            if (!(((v6_n >= 1 ? 1 : 0) & (v6_n <= 8 ? 1 : 0)) != 0)) goto L15;
            B.Statement = 2137;
            t7 = B.At(P.F_clampi(global::Bolt.Blitz.BlitzConvert.ToInt(v4_v), 0, 3), 2137);
            P.a_bestmedal[v6_n] = t7;
            L15: ;
            L14: ;
            B.Statement = 2138;
            if (!(global::Bolt.Blitz.StringCommands.Left(v3_k, 4) == "time")) goto L16;
            B.Statement = 2139;
            v6_n = global::Bolt.Blitz.BlitzConvert.ToInt(global::Bolt.Blitz.StringCommands.Mid(v3_k, 5, -1));
            if (!(((v6_n >= 1 ? 1 : 0) & (v6_n <= 8 ? 1 : 0)) != 0)) goto L17;
            B.Statement = 2141;
            t9 = B.At(P.F_clampf(global::Bolt.Blitz.BlitzConvert.ToFloat(v4_v), 0f, 99999f), 2141);
            P.a_besttime[v6_n] = t9;
            L17: ;
            L16: ;
            B.Statement = 2142;
            if (!(global::Bolt.Blitz.StringCommands.Left(v3_k, 5) == "cargo")) goto L18;
            B.Statement = 2143;
            v6_n = global::Bolt.Blitz.BlitzConvert.ToInt(global::Bolt.Blitz.StringCommands.Mid(v3_k, 6, -1));
            if (!(((v6_n >= 1 ? 1 : 0) & (v6_n <= 8 ? 1 : 0)) != 0)) goto L19;
            B.Statement = 2145;
            t11 = B.At(P.F_clampi(global::Bolt.Blitz.BlitzConvert.ToInt(v4_v), 0, 12), 2145);
            P.a_bestcargo[v6_n] = t11;
            L19: ;
            L18: ;
            goto L20;
            L7: ;
            B.Statement = 2127;
            P.g_unlocked = P.F_clampi(global::Bolt.Blitz.BlitzConvert.ToInt(v4_v), 1, 8);
            goto L20;
            L8: ;
            B.Statement = 2128;
            P.g_gamefinished = P.F_clampi(global::Bolt.Blitz.BlitzConvert.ToInt(v4_v), 0, 1);
            goto L20;
            L9: ;
            B.Statement = 2129;
            P.g_coins = P.F_clampi(global::Bolt.Blitz.BlitzConvert.ToInt(v4_v), 0, 999999);
            goto L20;
            L10: ;
            B.Statement = 2130;
            P.g_totalcoinsearned = P.F_clampi(global::Bolt.Blitz.BlitzConvert.ToInt(v4_v), 0, 9999999);
            goto L20;
            L11: ;
            B.Statement = 2131;
            P.g_upwheels = P.F_clampi(global::Bolt.Blitz.BlitzConvert.ToInt(v4_v), 0, 3);
            goto L20;
            L12: ;
            B.Statement = 2132;
            P.g_upsprings = P.F_clampi(global::Bolt.Blitz.BlitzConvert.ToInt(v4_v), 0, 3);
            goto L20;
            L13: ;
            B.Statement = 2133;
            P.g_upengine = P.F_clampi(global::Bolt.Blitz.BlitzConvert.ToInt(v4_v), 0, 3);
            goto L20;
            L20: ;
            goto L4;
            L6: ;
            B.Statement = 2146;
            global::Bolt.Blitz.FileCommands.CloseFile(B.Runtime, v1_f);
            v6_n = 1;
            goto L21;
            L22: ;
            B.Statement = 2148;
            if (!(P.a_bestmedal[v6_n] == 0)) goto L23;
            B.Statement = 2149;
            P.a_besttime[v6_n] = 0f;
            B.Statement = 2150;
            P.a_bestcargo[v6_n] = 0;
            L23: ;
            v6_n = v6_n + 1;
            L21: ;
            if (!(v6_n > 8)) goto L22;
            L1: ;
            return t0;
        }
    }

    public static int F_saveprogress()
    {
        unchecked
        {
            int t0 = default;
            int v1_f = default;
            int v2_n = default;
            string t3 = default;
            int t4 = default;
            string t5 = default;
            int t6 = default;
            string t7 = default;
            int t8 = default;
            t0 = default(int);
            v1_f = default(int);
            v2_n = default(int);
            B.Statement = 2152;
            if (!(P.F_saveenabled() == 0)) goto L0;
            t0 = default(int);
            goto L1;
            L0: ;
            B.Statement = 2154;
            v1_f = global::Bolt.Blitz.FileCommands.WriteFile(B.Runtime, "progress.cfg");
            if (!(v1_f == 0)) goto L2;
            t0 = default(int);
            goto L1;
            L2: ;
            B.Statement = 2157;
            global::Bolt.Blitz.StreamCommands.WriteLine(B.Runtime, v1_f, "unlocked=" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_unlocked));
            B.Statement = 2158;
            global::Bolt.Blitz.StreamCommands.WriteLine(B.Runtime, v1_f, "finished=" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_gamefinished));
            B.Statement = 2159;
            global::Bolt.Blitz.StreamCommands.WriteLine(B.Runtime, v1_f, "coins=" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_coins));
            B.Statement = 2160;
            global::Bolt.Blitz.StreamCommands.WriteLine(B.Runtime, v1_f, "earned=" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_totalcoinsearned));
            B.Statement = 2161;
            global::Bolt.Blitz.StreamCommands.WriteLine(B.Runtime, v1_f, "wheels=" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_upwheels));
            B.Statement = 2162;
            global::Bolt.Blitz.StreamCommands.WriteLine(B.Runtime, v1_f, "springs=" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_upsprings));
            B.Statement = 2163;
            global::Bolt.Blitz.StreamCommands.WriteLine(B.Runtime, v1_f, "engine=" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_upengine));
            v2_n = 1;
            goto L3;
            L4: ;
            B.Statement = 2165;
            t3 = "medal" + global::Bolt.Blitz.BlitzConvert.ToString(v2_n) + "=" + global::Bolt.Blitz.BlitzConvert.ToString(P.a_bestmedal[v2_n]);
            t4 = v1_f;
            global::Bolt.Blitz.StreamCommands.WriteLine(B.Runtime, t4, t3);
            B.Statement = 2166;
            t5 = "time" + global::Bolt.Blitz.BlitzConvert.ToString(v2_n) + "=" + global::Bolt.Blitz.BlitzConvert.ToString(P.a_besttime[v2_n]);
            t6 = v1_f;
            global::Bolt.Blitz.StreamCommands.WriteLine(B.Runtime, t6, t5);
            B.Statement = 2167;
            t7 = "cargo" + global::Bolt.Blitz.BlitzConvert.ToString(v2_n) + "=" + global::Bolt.Blitz.BlitzConvert.ToString(P.a_bestcargo[v2_n]);
            t8 = v1_f;
            global::Bolt.Blitz.StreamCommands.WriteLine(B.Runtime, t8, t7);
            v2_n = v2_n + 1;
            L3: ;
            if (!(v2_n > 8)) goto L4;
            B.Statement = 2169;
            global::Bolt.Blitz.FileCommands.CloseFile(B.Runtime, v1_f);
            L1: ;
            return t0;
        }
    }

    public static int F_resetprogress()
    {
        unchecked
        {
            int v0_n = default;
            int t1 = default;
            v0_n = default(int);
            t1 = default(int);
            P.g_unlocked = 1;
            P.g_gamefinished = 0;
            P.g_coins = 0;
            P.g_totalcoinsearned = 0;
            P.g_upwheels = 0;
            P.g_upsprings = 0;
            P.g_upengine = 0;
            v0_n = 1;
            goto L0;
            L1: ;
            B.Statement = 2178;
            P.a_bestmedal[v0_n] = 0;
            B.Statement = 2179;
            P.a_besttime[v0_n] = 0f;
            B.Statement = 2180;
            P.a_bestcargo[v0_n] = 0;
            v0_n = v0_n + 1;
            L0: ;
            if (!(v0_n > 8)) goto L1;
            B.Statement = 2182;
            P.F_saveprogress();
            return t1;
        }
    }

    public static float F_uiscale()
    {
        unchecked
        {
            float t0 = default;
            t0 = default(float);
            t0 = (float)P.g_gh / 720f;
            goto L0;
            L0: ;
            return t0;
        }
    }

    public static int F_loadany(int v0_h, int v1_bold)
    {
        unchecked
        {
            int v2_f = default;
            int t3 = default;
            v2_f = default(int);
            t3 = default(int);
            v2_f = 0;
            B.Statement = 2185;
            if (!(global::Bolt.Blitz.PlatformCommands.IsMacOS() != 0)) goto L0;
            B.Statement = 2186;
            v2_f = global::Bolt.Blitz.TextCommands.LoadFont(B.Runtime, "Helvetica Neue", v0_h, v1_bold, 0, 0);
            L0: ;
            if (!(v2_f == 0)) goto L1;
            B.Statement = 2188;
            v2_f = global::Bolt.Blitz.TextCommands.LoadFont(B.Runtime, "Segoe UI", v0_h, v1_bold, 0, 0);
            L1: ;
            if (!(v2_f == 0)) goto L2;
            B.Statement = 2190;
            v2_f = global::Bolt.Blitz.TextCommands.LoadFont(B.Runtime, "Arial", v0_h, v1_bold, 0, 0);
            L2: ;
            if (!(v2_f == 0)) goto L3;
            B.Statement = 2192;
            v2_f = global::Bolt.Blitz.TextCommands.LoadFont(B.Runtime, "Helvetica", v0_h, v1_bold, 0, 0);
            L3: ;
            if (!(v2_f == 0)) goto L4;
            B.Statement = 2194;
            v2_f = global::Bolt.Blitz.TextCommands.LoadFont(B.Runtime, "DejaVu Sans", v0_h, v1_bold, 0, 0);
            L4: ;
            t3 = v2_f;
            goto L5;
            L5: ;
            return t3;
        }
    }

    public static int F_loadfonts()
    {
        unchecked
        {
            float v0_sc = default;
            int t1 = default;
            v0_sc = default(float);
            t1 = default(int);
            B.Statement = 2196;
            v0_sc = P.F_uiscale();
            B.Statement = 2197;
            P.g_fonttitle = P.F_loadany(global::Bolt.Blitz.BlitzConvert.ToInt(100f * v0_sc), 1);
            B.Statement = 2198;
            P.g_fontbig = P.F_loadany(global::Bolt.Blitz.BlitzConvert.ToInt(46f * v0_sc), 1);
            B.Statement = 2199;
            P.g_fontmenu = P.F_loadany(global::Bolt.Blitz.BlitzConvert.ToInt(30f * v0_sc), 1);
            B.Statement = 2200;
            P.g_fontmed = P.F_loadany(22, 1);
            B.Statement = 2201;
            P.g_fontsmall = P.F_loadany(global::Bolt.Blitz.BlitzConvert.ToInt(22f * v0_sc), 0);
            B.Statement = 2202;
            P.g_fonttiny = P.F_loadany(13, 0);
            if (!(P.g_fontmed == 0)) goto L0;
            P.g_fontmed = P.g_fontsmall;
            L0: ;
            if (!(P.g_fonttitle == 0)) goto L1;
            P.g_fonttitle = P.g_fontmed;
            L1: ;
            if (!(P.g_fontbig == 0)) goto L2;
            P.g_fontbig = P.g_fontmed;
            L2: ;
            if (!(P.g_fontmenu == 0)) goto L3;
            P.g_fontmenu = P.g_fontmed;
            L3: ;
            if (!(P.g_fontsmall == 0)) goto L4;
            P.g_fontsmall = P.g_fontmed;
            L4: ;
            if (!(P.g_fonttiny == 0)) goto L5;
            P.g_fonttiny = P.g_fontmed;
            L5: ;
            return t1;
        }
    }

    public static int F_opendisplay()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            B.Statement = 2215;
            P.g_gw = P.F_winw(P.g_winsize);
            B.Statement = 2216;
            P.g_gh = P.F_winh(P.g_winsize);
            if (!(P.g_autotest != 0)) goto L0;
            P.g_gw = 1280;
            P.g_gh = 720;
            L0: ;
            B.Statement = 2220;
            global::Bolt.Blitz.GraphicsCommands.Graphics(B.Runtime, P.g_gw, P.g_gh, 0, 2);
            B.Statement = 2221;
            global::Bolt.Blitz.GraphicsCommands.SetBuffer(B.Runtime, global::Bolt.Blitz.GraphicsCommands.BackBuffer(B.Runtime));
            B.Statement = 2222;
            global::Bolt.Blitz.SystemCommands.AppTitle(B.Runtime, "Cargo Hill", "");
            B.Statement = 2223;
            P.F_loadfonts();
            return t0;
        }
    }

    public static int F_shadowtext(int v0_x, int v1_y, string v2_t, int v3_r, int v4_g, int v5_b, int v6_align)
    {
        unchecked
        {
            int t7 = default;
            t7 = default(int);
            if (!(v6_align == 1)) goto L0;
            B.Statement = 2225;
            v0_x = v0_x - (global::Bolt.Blitz.TextCommands.StringWidth(B.Runtime, v2_t) >> 1);
            L0: ;
            if (!(v6_align == 2)) goto L1;
            B.Statement = 2227;
            v0_x = v0_x - global::Bolt.Blitz.TextCommands.StringWidth(B.Runtime, v2_t);
            L1: ;
            B.Statement = 2228;
            if (!(global::Bolt.Blitz.TextCommands.FontHeight(B.Runtime) > 18)) goto L2;
            B.Statement = 2229;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 10, 12, 20);
            B.Statement = 2230;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, v0_x + 2, v1_y + 2, v2_t, 0, 0);
            L2: ;
            B.Statement = 2231;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, v3_r, v4_g, v5_b);
            B.Statement = 2232;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, v0_x, v1_y, v2_t, 0, 0);
            return t7;
        }
    }

    public static int F_panel(int v0_x, int v1_y, int v2_w, int v3_h)
    {
        unchecked
        {
            int t4 = default;
            t4 = default(int);
            B.Statement = 2233;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 8, 10, 16);
            B.Statement = 2234;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v0_x + 5, v1_y + 5, v2_w, v3_h, 1);
            B.Statement = 2235;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 26, 32, 46);
            B.Statement = 2236;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v0_x, v1_y, v2_w, v3_h, 1);
            B.Statement = 2237;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 170, 60);
            B.Statement = 2238;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v0_x, v1_y, v2_w, v3_h, 0);
            B.Statement = 2239;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 120, 80, 30);
            B.Statement = 2240;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v0_x + 1, v1_y + 1, v2_w - 2, v3_h - 2, 0);
            return t4;
        }
    }

    public static int F_medaldot(int v0_x, int v1_y, int v2_r, int v3_m)
    {
        unchecked
        {
            int t4 = default;
            int v5_cr = default;
            int v6_cg = default;
            int v7_cb = default;
            t4 = default(int);
            v5_cr = default(int);
            v6_cg = default(int);
            v7_cb = default(int);
            if (!(v3_m <= 0)) goto L0;
            B.Statement = 2242;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 90, 96, 110);
            B.Statement = 2243;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, v0_x - v2_r, v1_y - v2_r, v2_r * 2, v2_r * 2, 0);
            t4 = default(int);
            goto L1;
            L0: ;
            switch (v3_m)
            {
                case 1: goto L2;
                case 2: goto L3;
            }
            v5_cr = 255;
            v6_cg = 205;
            v7_cb = 50;
            goto L4;
            L2: ;
            v5_cr = 205;
            v6_cg = 125;
            v7_cb = 60;
            goto L4;
            L3: ;
            v5_cr = 200;
            v6_cg = 208;
            v7_cb = 220;
            goto L4;
            L4: ;
            B.Statement = 2258;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v5_cr * 0.55f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_cg * 0.55f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v7_cb * 0.55f));
            B.Statement = 2259;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, v0_x - v2_r, v1_y - v2_r, v2_r * 2, v2_r * 2, 1);
            B.Statement = 2260;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, v5_cr, v6_cg, v7_cb);
            B.Statement = 2261;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, v0_x - v2_r + 3, v1_y - v2_r + 3, v2_r * 2 - 6, v2_r * 2 - 6, 1);
            B.Statement = 2262;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v5_cr * 0.7f + 60f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_cg * 0.7f + 60f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v7_cb * 0.7f + 60f));
            B.Statement = 2263;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_x - (float)v2_r * 0.45f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_y - (float)v2_r * 0.6f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v2_r * 0.5f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v2_r * 0.4f), 1);
            L1: ;
            return t4;
        }
    }

    public static int F_menunav(int v0_sel, int v1_count)
    {
        unchecked
        {
            int v2_up = default;
            int v3_dn = default;
            int v4_lf = default;
            int v5_rt = default;
            int v6_ok = default;
            int v7_esc = default;
            int t8 = default;
            v2_up = default(int);
            v3_dn = default(int);
            v4_lf = default(int);
            v5_rt = default(int);
            v6_ok = default(int);
            v7_esc = default(int);
            t8 = default(int);
            P.g_menuact = 0;
            B.Statement = 2265;
            v2_up = global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 200) + global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 17);
            B.Statement = 2266;
            v3_dn = global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 208) + global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 31);
            B.Statement = 2267;
            v4_lf = global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 203) + global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 30);
            B.Statement = 2268;
            v5_rt = global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 205) + global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 32);
            B.Statement = 2269;
            v6_ok = global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 28) + global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 57) + global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 156);
            B.Statement = 2270;
            v7_esc = global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 1);
            if (!(v7_esc > 0)) goto L0;
            P.g_menuact = 2;
            t8 = v0_sel;
            goto L1;
            L0: ;
            if (!(v2_up > 0)) goto L2;
            v0_sel = v0_sel - 1;
            B.Statement = 2276;
            P.F_playsfx(P.g_sndmove, 0.6f);
            L2: ;
            if (!(v3_dn > 0)) goto L3;
            v0_sel = v0_sel + 1;
            B.Statement = 2279;
            P.F_playsfx(P.g_sndmove, 0.6f);
            L3: ;
            if (!(v0_sel < 0)) goto L4;
            v0_sel = v1_count - 1;
            L4: ;
            if (!(v0_sel >= v1_count)) goto L5;
            v0_sel = 0;
            L5: ;
            if (!(v4_lf > 0)) goto L6;
            P.g_menuact = 3;
            L6: ;
            if (!(v5_rt > 0)) goto L7;
            P.g_menuact = 4;
            L7: ;
            if (!(v6_ok > 0)) goto L8;
            P.g_menuact = 1;
            L8: ;
            t8 = v0_sel;
            goto L1;
            L1: ;
            return t8;
        }
    }

    public static int F_anykey()
    {
        unchecked
        {
            int v0_k = default;
            int t1 = default;
            v0_k = default(int);
            t1 = default(int);
            B.Statement = 2291;
            v0_k = global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 1) + global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 28) + global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 57) + global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 156);
            t1 = v0_k > 0 ? 1 : 0;
            goto L0;
            L0: ;
            return t1;
        }
    }

    public static int F_autostep(string v0_name)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            if (!(P.g_autotest == 0)) goto L0;
            t1 = 0;
            goto L1;
            L0: ;
            P.g_scrframes = P.g_scrframes + 1;
            if (!(P.g_scrframes == 2)) goto L2;
            B.Statement = 2297;
            P.F_shot(v0_name);
            L2: ;
            if (!(P.g_scrframes >= 3)) goto L3;
            t1 = 1;
            goto L1;
            L3: ;
            t1 = 0;
            goto L1;
            L1: ;
            return t1;
        }
    }

    public static int F_shot(string v0_name)
    {
        unchecked
        {
            int t1 = default;
            string t2 = default;
            int t3 = default;
            t1 = default(int);
            if (!(P.g_shotmode == 0)) goto L0;
            t1 = default(int);
            goto L1;
            L0: ;
            B.Statement = 2303;
            t2 = P.g_shotdir + v0_name + ".bmp";
            t3 = global::Bolt.Blitz.GraphicsCommands.BackBuffer(B.Runtime);
            global::Bolt.Blitz.PixelCommands.SaveBuffer(B.Runtime, t3, t2);
            L1: ;
            return t1;
        }
    }

    public static int F_endframe()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            B.Statement = 2304;
            P.F_updatemusic();
            if (!(P.g_autotest != 0)) goto L0;
            B.Statement = 2306;
            global::Bolt.Blitz.GraphicsCommands.Flip(B.Runtime, 0);
            goto L1;
            L0: ;
            B.Statement = 2307;
            global::Bolt.Blitz.GraphicsCommands.Flip(B.Runtime, 1);
            L1: ;
            return t0;
        }
    }

    public static int F_menudraw(int v0_cx, int v1_y0, int v2_w, int v3_sel)
    {
        unchecked
        {
            int v4_h = default;
            int v5_i = default;
            int v6_y = default;
            int t7 = default;
            string t8 = default;
            int t9 = default;
            int t10 = default;
            string t11 = default;
            int t12 = default;
            int t13 = default;
            v4_h = default(int);
            v5_i = default(int);
            v6_y = default(int);
            t13 = default(int);
            B.Statement = 2308;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmenu);
            B.Statement = 2309;
            v4_h = global::Bolt.Blitz.TextCommands.FontHeight(B.Runtime) + 14;
            v5_i = 0;
            goto L0;
            L1: ;
            v6_y = v1_y0 + v5_i * v4_h;
            if (!(v5_i == v3_sel)) goto L2;
            B.Statement = 2313;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 170, 60);
            B.Statement = 2314;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v0_cx - (v2_w >> 1), v6_y, v2_w, v4_h - 4, 1);
            B.Statement = 2315;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 40, 24, 8);
            B.Statement = 2316;
            t7 = v0_cx - (global::Bolt.Blitz.TextCommands.StringWidth(B.Runtime, P.a_menuitem[v5_i]) >> 1);
            t8 = P.a_menuitem[v5_i];
            t9 = v6_y + 5;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, t7, t9, t8, 0, 0);
            goto L3;
            L2: ;
            B.Statement = 2317;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 220, 226, 236);
            B.Statement = 2318;
            t10 = v0_cx - (global::Bolt.Blitz.TextCommands.StringWidth(B.Runtime, P.a_menuitem[v5_i]) >> 1);
            t11 = P.a_menuitem[v5_i];
            t12 = v6_y + 5;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, t10, t12, t11, 0, 0);
            L3: ;
            v5_i = v5_i + 1;
            L0: ;
            if (!(v5_i > P.g_menucount - 1)) goto L1;
            return t13;
        }
    }

    public static int F_menuheight()
    {
        unchecked
        {
            int t0 = default;
            int t1 = default;
            t1 = default(int);
            B.Statement = 2320;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmenu);
            B.Statement = 2321;
            t1 = P.Seq(t0 = global::Bolt.Blitz.TextCommands.FontHeight(B.Runtime) + 14, P.g_menucount * t0);
            goto L0;
            L0: ;
            return t1;
        }
    }

    public static int F_confirm(string v0_msg)
    {
        unchecked
        {
            int t1 = default;
            int v2_sel = default;
            int v3_pw = default;
            int v4_ph = default;
            int t5 = default;
            string t6 = default;
            int t7 = default;
            float t8 = default;
            float t9 = default;
            int t10 = default;
            int t11 = default;
            int t12 = default;
            int t13 = default;
            t1 = default(int);
            v2_sel = default(int);
            v3_pw = default(int);
            v4_ph = default(int);
            if (!(P.g_autotest != 0)) goto L0;
            t1 = 0;
            goto L1;
            L0: ;
            v2_sel = 1;
            B.Statement = 2325;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            L2: ;
            B.Statement = 2327;
            P.F_drawback();
            B.Statement = 2328;
            v3_pw = global::Bolt.Blitz.BlitzConvert.ToInt(560f * P.F_uiscale());
            B.Statement = 2329;
            v4_ph = global::Bolt.Blitz.BlitzConvert.ToInt(230f * P.F_uiscale());
            B.Statement = 2330;
            P.F_panel((P.g_gw >> 1) - (v3_pw >> 1), (P.g_gh >> 1) - (v4_ph >> 1), v3_pw, v4_ph);
            B.Statement = 2331;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmenu);
            B.Statement = 2332;
            t5 = global::Bolt.Blitz.BlitzConvert.ToInt((float)((P.g_gh >> 1) - (v4_ph >> 1)) + 24f * B.At(P.F_uiscale(), 2332));
            t6 = v0_msg;
            t7 = P.g_gw >> 1;
            P.F_shadowtext(t7, t5, t6, 255, 240, 200, 1);
            P.g_menucount = 2;
            B.Statement = 2334;
            P.a_menuitem[0] = "Yes";
            B.Statement = 2335;
            P.a_menuitem[1] = "No";
            B.Statement = 2336;
            v2_sel = P.F_menunav(v2_sel, 2);
            if (!(((P.g_menuact == 3 ? 1 : 0) | (P.g_menuact == 4 ? 1 : 0)) != 0)) goto L3;
            v2_sel = 1 - v2_sel;
            L3: ;
            B.Statement = 2339;
            t10 = global::Bolt.Blitz.BlitzConvert.ToInt(P.Seq(t9 = 20f * B.At(P.F_uiscale(), 2339), (float)(P.g_gh >> 1) - t9));
            t11 = global::Bolt.Blitz.BlitzConvert.ToInt(200f * B.At(P.F_uiscale(), 2339));
            t12 = v2_sel;
            t13 = P.g_gw >> 1;
            P.F_menudraw(t13, t10, t11, t12);
            B.Statement = 2340;
            P.F_endframe();
            if (!(P.g_menuact == 2)) goto L4;
            B.Statement = 2342;
            P.F_playsfx(P.g_sndback, 1f);
            t1 = 0;
            goto L1;
            L4: ;
            if (!(P.g_menuact == 1)) goto L5;
            B.Statement = 2345;
            P.F_playsfx(P.g_sndclick, 1f);
            t1 = v2_sel == 0 ? 1 : 0;
            goto L1;
            L5: ;
            goto L2;
            L1: ;
            return t1;
        }
    }

    public static int F_backdropstart()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            B.Statement = 2347;
            P.F_startlevel(1);
            B.Statement = 2348;
            P.F_updatecamera(1);
            P.g_backon = 1;
            P.g_backframes = 0;
            return t0;
        }
    }

    public static int F_backdrop()
    {
        unchecked
        {
            int v0_oldauto = default;
            float v1_oldvol = default;
            int t2 = default;
            v0_oldauto = default(int);
            v1_oldvol = default(float);
            t2 = default(int);
            if (!(((P.g_backon == 0 ? 1 : 0) | (P.g_playresult != 0 ? 1 : 0) | (P.g_backframes > 2700 ? 1 : 0)) != 0)) goto L0;
            B.Statement = 2352;
            P.F_backdropstart();
            L0: ;
            v0_oldauto = P.g_autotest;
            v1_oldvol = P.g_sfxvol;
            P.g_autotest = 1;
            P.g_sfxvol = 0f;
            B.Statement = 2357;
            P.F_playstep(1);
            P.g_autotest = v0_oldauto;
            P.g_sfxvol = v1_oldvol;
            B.Statement = 2360;
            P.F_stopengine();
            B.Statement = 2361;
            P.F_updatecamera(0);
            P.g_backframes = P.g_backframes + 1;
            B.Statement = 2363;
            P.F_drawlevel(P.g_backframes);
            return t2;
        }
    }

    public static int F_drawback()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            if (!(P.g_ingame != 0)) goto L0;
            B.Statement = 2365;
            P.F_drawlevel(P.g_levelframes);
            B.Statement = 2366;
            P.F_drawhud();
            goto L1;
            L0: ;
            B.Statement = 2367;
            P.F_backdrop();
            L1: ;
            return t0;
        }
    }

    public static int F_drawgradient(int v0_r1, int v1_g1, int v2_b1, int v3_r2, int v4_g2, int v5_b2)
    {
        unchecked
        {
            int v6_y = default;
            float v7_t = default;
            int t8 = default;
            v6_y = default(int);
            v7_t = default(float);
            t8 = default(int);
            v6_y = 0;
            goto L0;
            L1: ;
            v7_t = (float)v6_y / (float)P.g_gh;
            B.Statement = 2370;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_r1 + (float)(v3_r2 - v0_r1) * v7_t), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_g1 + (float)(v4_g2 - v1_g1) * v7_t), global::Bolt.Blitz.BlitzConvert.ToInt((float)v2_b1 + (float)(v5_b2 - v2_b1) * v7_t));
            B.Statement = 2371;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 0, v6_y, P.g_gw, 6, 1);
            v6_y = v6_y + 6;
            L0: ;
            if (!(v6_y > P.g_gh)) goto L1;
            return t8;
        }
    }

    public static int F_fillpoly(int v0_n)
    {
        unchecked
        {
            float v1_miny = default;
            float v2_maxy = default;
            int v3_i = default;
            int v4_y = default;
            int v5_cnt = default;
            int v6_j = default;
            float v7_y1 = default;
            float v8_y2 = default;
            float t9 = default;
            float t10 = default;
            float v11_tmp = default;
            float t12 = default;
            int t13 = default;
            int t14 = default;
            int t15 = default;
            int t16 = default;
            int t17 = default;
            v1_miny = default(float);
            v2_maxy = default(float);
            v3_i = default(int);
            v4_y = default(int);
            v5_cnt = default(int);
            v6_j = default(int);
            v7_y1 = default(float);
            v8_y2 = default(float);
            v11_tmp = default(float);
            t17 = default(int);
            B.Statement = 2373;
            v1_miny = P.a_polyy[0];
            B.Statement = 2374;
            v2_maxy = P.a_polyy[0];
            v3_i = 1;
            goto L0;
            L1: ;
            B.Statement = 2376;
            if (!(P.a_polyy[v3_i] < v1_miny)) goto L2;
            B.Statement = 2377;
            v1_miny = P.a_polyy[v3_i];
            L2: ;
            B.Statement = 2378;
            if (!!(P.a_polyy[v3_i] <= v2_maxy)) goto L3;
            B.Statement = 2379;
            v2_maxy = P.a_polyy[v3_i];
            L3: ;
            v3_i = v3_i + 1;
            L0: ;
            if (!(v3_i > v0_n - 1)) goto L1;
            v4_y = global::Bolt.Blitz.BlitzConvert.ToInt(v1_miny);
            goto L4;
            L5: ;
            v5_cnt = 0;
            v3_i = 0;
            goto L6;
            L7: ;
            B.Statement = 2384;
            v6_j = B.Modulo(v3_i + 1, v0_n);
            B.Statement = 2385;
            v7_y1 = P.a_polyy[v3_i];
            B.Statement = 2386;
            v8_y2 = P.a_polyy[v6_j];
            if (!(((v7_y1 <= (float)v4_y ? 1 : 0) & (!(v8_y2 <= (float)v4_y) ? 1 : 0) | (v8_y2 <= (float)v4_y ? 1 : 0) & (!(v7_y1 <= (float)v4_y) ? 1 : 0)) != 0)) goto L8;
            B.Statement = 2388;
            t10 = P.Seq(t9 = ((float)v4_y - v7_y1) * (P.a_polyx[v6_j] - P.a_polyx[v3_i]) / (v8_y2 - v7_y1), P.a_polyx[v3_i] + t9);
            P.a_polys[v5_cnt] = t10;
            v5_cnt = v5_cnt + 1;
            L8: ;
            v3_i = v3_i + 1;
            L6: ;
            if (!(v3_i > v0_n - 1)) goto L7;
            v3_i = 0;
            goto L9;
            L10: ;
            v6_j = 0;
            goto L11;
            L12: ;
            B.Statement = 2393;
            if (!!(P.a_polys[v6_j] <= P.a_polys[v6_j + 1])) goto L13;
            B.Statement = 2394;
            v11_tmp = P.a_polys[v6_j];
            B.Statement = 2395;
            t12 = P.a_polys[v6_j + 1];
            P.a_polys[v6_j] = t12;
            B.Statement = 2396;
            P.a_polys[v6_j + 1] = v11_tmp;
            L13: ;
            v6_j = v6_j + 1;
            L11: ;
            if (!(v6_j > v5_cnt - 2 - v3_i)) goto L12;
            v3_i = v3_i + 1;
            L9: ;
            if (!(v3_i > v5_cnt - 2)) goto L10;
            v3_i = 0;
            goto L14;
            L15: ;
            B.Statement = 2400;
            t13 = global::Bolt.Blitz.BlitzConvert.ToInt(P.a_polys[v3_i + 1]);
            t14 = v4_y;
            t15 = v4_y;
            t16 = global::Bolt.Blitz.BlitzConvert.ToInt(P.a_polys[v3_i]);
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, t16, t15, t13, t14);
            v3_i = v3_i + 2;
            L14: ;
            if (!(v3_i > v5_cnt - 2)) goto L15;
            v4_y = v4_y + 1;
            L4: ;
            if (!(v4_y > global::Bolt.Blitz.BlitzConvert.ToInt(v2_maxy))) goto L5;
            return t17;
        }
    }

    public static int F_drawbolt(int v0_x, int v1_y, int v2_s, int v3_r, int v4_g, int v5_b)
    {
        unchecked
        {
            int v6_i = default;
            float t7 = default;
            float t8 = default;
            float t9 = default;
            float t10 = default;
            int t11 = default;
            v6_i = default(int);
            t11 = default(int);
            B.Statement = 2403;
            P.a_polyx[0] = 0.6f;
            B.Statement = 2404;
            P.a_polyy[0] = 0f;
            B.Statement = 2405;
            P.a_polyx[1] = 0.12f;
            B.Statement = 2406;
            P.a_polyy[1] = 0.56f;
            B.Statement = 2407;
            P.a_polyx[2] = 0.44f;
            B.Statement = 2408;
            P.a_polyy[2] = 0.56f;
            B.Statement = 2409;
            P.a_polyx[3] = 0.28f;
            B.Statement = 2410;
            P.a_polyy[3] = 1f;
            B.Statement = 2411;
            P.a_polyx[4] = 0.88f;
            B.Statement = 2412;
            P.a_polyy[4] = 0.38f;
            B.Statement = 2413;
            P.a_polyx[5] = 0.54f;
            B.Statement = 2414;
            P.a_polyy[5] = 0.38f;
            B.Statement = 2415;
            P.a_polyx[6] = 0.78f;
            B.Statement = 2416;
            P.a_polyy[6] = 0f;
            v6_i = 0;
            goto L0;
            L1: ;
            B.Statement = 2418;
            t8 = P.Seq(t7 = P.a_polyx[v6_i] * (float)v2_s, (float)v0_x + t7);
            P.a_polyx[v6_i] = t8;
            B.Statement = 2419;
            t10 = P.Seq(t9 = P.a_polyy[v6_i] * (float)v2_s, (float)v1_y + t9);
            P.a_polyy[v6_i] = t10;
            v6_i = v6_i + 1;
            L0: ;
            if (!(v6_i > 6)) goto L1;
            B.Statement = 2421;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, v3_r, v4_g, v5_b);
            B.Statement = 2422;
            P.F_fillpoly(7);
            return t11;
        }
    }

    public static int F_tiercolor(int v0_l)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            switch (v0_l)
            {
                case 0: goto L0;
                case 1: goto L1;
                case 2: goto L2;
            }
            P.g_tcr = 255;
            P.g_tcg = 205;
            P.g_tcb = 50;
            goto L3;
            L0: ;
            P.g_tcr = 150;
            P.g_tcg = 150;
            P.g_tcb = 165;
            goto L3;
            L1: ;
            P.g_tcr = 80;
            P.g_tcg = 160;
            P.g_tcb = 255;
            goto L3;
            L2: ;
            P.g_tcr = 90;
            P.g_tcg = 210;
            P.g_tcb = 110;
            goto L3;
            L3: ;
            return t1;
        }
    }

    public static int F_upget(int v0_i)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            if (!(v0_i == 0)) goto L0;
            t1 = P.g_upwheels;
            goto L1;
            L0: ;
            if (!(v0_i == 1)) goto L2;
            t1 = P.g_upsprings;
            goto L1;
            L2: ;
            t1 = P.g_upengine;
            goto L1;
            L1: ;
            return t1;
        }
    }

    public static int F_upset(int v0_i, int v1_v)
    {
        unchecked
        {
            int t2 = default;
            t2 = default(int);
            if (!(v0_i == 0)) goto L0;
            P.g_upwheels = v1_v;
            L0: ;
            if (!(v0_i == 1)) goto L1;
            P.g_upsprings = v1_v;
            L1: ;
            if (!(v0_i == 2)) goto L2;
            P.g_upengine = v1_v;
            L2: ;
            return t2;
        }
    }

    public static int F_upcost(int v0_l)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            switch (v0_l)
            {
                case 0: goto L0;
                case 1: goto L1;
                case 2: goto L2;
            }
            goto L3;
            L0: ;
            t1 = 60;
            goto L4;
            goto L3;
            L1: ;
            t1 = 140;
            goto L4;
            goto L3;
            L2: ;
            t1 = 260;
            goto L4;
            goto L3;
            L3: ;
            t1 = 0;
            goto L4;
            L4: ;
            return t1;
        }
    }

    public static string F_upname(int v0_i)
    {
        unchecked
        {
            string t1 = default;
            t1 = "";
            if (!(v0_i == 0)) goto L0;
            t1 = "Wheels";
            goto L1;
            L0: ;
            if (!(v0_i == 1)) goto L2;
            t1 = "Suspension";
            goto L1;
            L2: ;
            t1 = "Engine";
            goto L1;
            L1: ;
            return t1;
        }
    }

    public static string F_uptext(int v0_i, int v1_l)
    {
        unchecked
        {
            string t2 = default;
            t2 = "";
            if (!(v1_l >= 3)) goto L0;
            t2 = "Fully upgraded.";
            goto L1;
            L0: ;
            if (!(v0_i == 0)) goto L2;
            switch (v1_l)
            {
                case 0: goto L3;
                case 1: goto L4;
            }
            t2 = "Racing slicks: sticks like glue.";
            goto L1;
            goto L5;
            L3: ;
            t2 = "Softer tyres: more grip on slopes.";
            goto L1;
            goto L5;
            L4: ;
            t2 = "Deep tread: climbs steep hills.";
            goto L1;
            goto L5;
            L5: ;
            L2: ;
            if (!(v0_i == 1)) goto L6;
            switch (v1_l)
            {
                case 0: goto L7;
                case 1: goto L8;
            }
            t2 = "Sport suspension: lands softly.";
            goto L1;
            goto L9;
            L7: ;
            t2 = "Firmer springs: the cargo bounces less.";
            goto L1;
            goto L9;
            L8: ;
            t2 = "Tuned dampers: smoother over bumps.";
            goto L1;
            goto L9;
            L9: ;
            L6: ;
            switch (v1_l)
            {
                case 0: goto L10;
                case 1: goto L11;
            }
            t2 = "Full power, top speed 640.";
            goto L1;
            goto L12;
            L10: ;
            t2 = "More power, top speed 500.";
            goto L1;
            goto L12;
            L11: ;
            t2 = "More power, top speed 570.";
            goto L1;
            goto L12;
            L12: ;
            L1: ;
            return t2;
        }
    }

    public static int F_cartpicinit(float v0_s)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            P.g_pics = v0_s;
            B.Statement = 2474;
            P.g_picfloor = global::Bolt.Blitz.ImageCommands.CopyImage(B.Runtime, P.g_imgfloor);
            B.Statement = 2475;
            global::Bolt.Blitz.ImageCommands.ScaleImage(B.Runtime, P.g_picfloor, v0_s, v0_s);
            B.Statement = 2476;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_picfloor);
            B.Statement = 2477;
            P.g_piccab = global::Bolt.Blitz.ImageCommands.CopyImage(B.Runtime, P.g_imgcab);
            B.Statement = 2478;
            global::Bolt.Blitz.ImageCommands.ScaleImage(B.Runtime, P.g_piccab, v0_s, v0_s);
            B.Statement = 2479;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_piccab);
            B.Statement = 2480;
            P.g_picback = global::Bolt.Blitz.ImageCommands.CopyImage(B.Runtime, P.g_imgback);
            B.Statement = 2481;
            global::Bolt.Blitz.ImageCommands.ScaleImage(B.Runtime, P.g_picback, v0_s, v0_s);
            B.Statement = 2482;
            global::Bolt.Blitz.ImageCommands.MidHandle(B.Runtime, P.g_picback);
            return t1;
        }
    }

    public static int F_cartpicfree()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            if (!(P.g_picfloor != 0)) goto L0;
            B.Statement = 2484;
            global::Bolt.Blitz.ImageCommands.FreeImage(B.Runtime, P.g_picfloor);
            P.g_picfloor = 0;
            L0: ;
            if (!(P.g_piccab != 0)) goto L1;
            B.Statement = 2487;
            global::Bolt.Blitz.ImageCommands.FreeImage(B.Runtime, P.g_piccab);
            P.g_piccab = 0;
            L1: ;
            if (!(P.g_picback != 0)) goto L2;
            B.Statement = 2490;
            global::Bolt.Blitz.ImageCommands.FreeImage(B.Runtime, P.g_picback);
            P.g_picback = 0;
            L2: ;
            return t0;
        }
    }

    public static int F_picline(int v0_x1, int v1_y1, int v2_x2, int v3_y2, int v4_w)
    {
        unchecked
        {
            int v5_k = default;
            int t6 = default;
            v5_k = default(int);
            t6 = default(int);
            v5_k = -v4_w >> 1;
            goto L0;
            L1: ;
            B.Statement = 2493;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, v0_x1, v1_y1 + v5_k, v2_x2, v3_y2 + v5_k);
            v5_k = v5_k + 1;
            L0: ;
            if (!(v5_k > v4_w >> 1)) goto L1;
            return t6;
        }
    }

    public static int F_picspring(float v0_x1, float v1_y1, float v2_x2, float v3_y2, int v4_r, int v5_g, int v6_b)
    {
        unchecked
        {
            float v7_dx = default;
            float v8_dy = default;
            float v9_l = default;
            int t10 = default;
            float v11_nx = default;
            float v12_ny = default;
            float v13_px = default;
            float v14_py = default;
            int v15_i = default;
            float v16_t = default;
            float v17_sg = default;
            float v18_qx = default;
            float v19_qy = default;
            v7_dx = default(float);
            v8_dy = default(float);
            v9_l = default(float);
            t10 = default(int);
            v11_nx = default(float);
            v12_ny = default(float);
            v13_px = default(float);
            v14_py = default(float);
            v15_i = default(int);
            v16_t = default(float);
            v17_sg = default(float);
            v18_qx = default(float);
            v19_qy = default(float);
            v7_dx = v2_x2 - v0_x1;
            v8_dy = v3_y2 - v1_y1;
            B.Statement = 2497;
            v9_l = global::Bolt.Blitz.MathCommands.Sqr(v7_dx * v7_dx + v8_dy * v8_dy);
            if (!(v9_l < 1f)) goto L0;
            t10 = default(int);
            goto L1;
            L0: ;
            v11_nx = -v8_dy / v9_l * 7f * P.g_pics;
            v12_ny = v7_dx / v9_l * 7f * P.g_pics;
            v13_px = v0_x1;
            v14_py = v1_y1;
            B.Statement = 2504;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, v4_r, v5_g, v6_b);
            v15_i = 1;
            goto L2;
            L3: ;
            v16_t = (float)v15_i / 9f;
            v17_sg = 0f;
            if (!(v15_i < 9)) goto L4;
            B.Statement = 2509;
            v17_sg = (float)(B.Modulo(v15_i, 2) * 2 - 1);
            L4: ;
            v18_qx = v0_x1 + v7_dx * v16_t + v11_nx * v17_sg;
            v19_qy = v1_y1 + v8_dy * v16_t + v12_ny * v17_sg;
            B.Statement = 2512;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt(v13_px), global::Bolt.Blitz.BlitzConvert.ToInt(v14_py), global::Bolt.Blitz.BlitzConvert.ToInt(v18_qx), global::Bolt.Blitz.BlitzConvert.ToInt(v19_qy));
            B.Statement = 2513;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt(v13_px + 1f), global::Bolt.Blitz.BlitzConvert.ToInt(v14_py), global::Bolt.Blitz.BlitzConvert.ToInt(v18_qx + 1f), global::Bolt.Blitz.BlitzConvert.ToInt(v19_qy));
            v13_px = v18_qx;
            v14_py = v19_qy;
            v15_i = v15_i + 1;
            L2: ;
            if (!(v15_i > 9)) goto L3;
            L1: ;
            return t10;
        }
    }

    public static int F_cartpicdraw(int v0_cx, int v1_cy, float v2_wang, int v3_hi)
    {
        unchecked
        {
            float v4_s = default;
            int v5_wx = default;
            int v6_wy = default;
            int v7_px = default;
            int v8_py = default;
            int v9_wr = default;
            int v10_k = default;
            int v11_x = default;
            int v12_y = default;
            int v13_i = default;
            float v14_a = default;
            float t15 = default;
            float t16 = default;
            int t17 = default;
            int t18 = default;
            int t19 = default;
            int t20 = default;
            float t21 = default;
            float t22 = default;
            int t23 = default;
            int t24 = default;
            int t25 = default;
            int t26 = default;
            int t27 = default;
            v4_s = default(float);
            v5_wx = default(int);
            v6_wy = default(int);
            v7_px = default(int);
            v8_py = default(int);
            v9_wr = default(int);
            v10_k = default(int);
            v11_x = default(int);
            v12_y = default(int);
            v13_i = default(int);
            v14_a = default(float);
            t27 = default(int);
            v4_s = P.g_pics;
            v5_wx = global::Bolt.Blitz.BlitzConvert.ToInt(60f * v4_s);
            v6_wy = global::Bolt.Blitz.BlitzConvert.ToInt(40f * v4_s);
            v7_px = global::Bolt.Blitz.BlitzConvert.ToInt(34f * v4_s);
            v8_py = global::Bolt.Blitz.BlitzConvert.ToInt(8f * v4_s);
            v9_wr = global::Bolt.Blitz.BlitzConvert.ToInt(24f * v4_s);
            B.Statement = 2523;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 70, 70, 82);
            B.Statement = 2524;
            P.F_picline(v0_cx - v7_px, v1_cy + v8_py, v0_cx - v5_wx, v1_cy + v6_wy, global::Bolt.Blitz.BlitzConvert.ToInt(6f * v4_s));
            B.Statement = 2525;
            P.F_picline(v0_cx + v7_px, v1_cy + v8_py, v0_cx + v5_wx, v1_cy + v6_wy, global::Bolt.Blitz.BlitzConvert.ToInt(6f * v4_s));
            B.Statement = 2526;
            P.F_tiercolor(P.g_upengine);
            B.Statement = 2527;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_tcr * 0.5f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_tcg * 0.5f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_tcb * 0.5f));
            B.Statement = 2528;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_cx - 26f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_cy + 6f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt(52f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt(20f * v4_s), 1);
            B.Statement = 2529;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, P.g_tcr, P.g_tcg, P.g_tcb);
            B.Statement = 2530;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_cx - 24f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_cy + 8f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt(48f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt(16f * v4_s), 1);
            B.Statement = 2531;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 40, 40, 48);
            B.Statement = 2532;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_cx - 18f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_cy + 12f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt(36f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt(3f * v4_s), 1);
            if (!(v3_hi == 2)) goto L0;
            B.Statement = 2534;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 200, 90);
            B.Statement = 2535;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_cx - 30f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_cy + 2f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt(60f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt(28f * v4_s), 0);
            B.Statement = 2536;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_cx - 31f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_cy + 1f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt(62f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt(30f * v4_s), 0);
            L0: ;
            B.Statement = 2537;
            P.F_tiercolor(P.g_upsprings);
            B.Statement = 2538;
            P.F_picspring((float)(v0_cx - v5_wx), (float)(v1_cy + v6_wy), (float)v0_cx - 76f * v4_s, (float)v1_cy - 12f * v4_s, P.g_tcr, P.g_tcg, P.g_tcb);
            B.Statement = 2539;
            P.F_picspring((float)(v0_cx + v5_wx), (float)(v1_cy + v6_wy), (float)v0_cx + 57f * v4_s, (float)v1_cy - 14f * v4_s, P.g_tcr, P.g_tcg, P.g_tcb);
            if (!(v3_hi == 1)) goto L1;
            B.Statement = 2541;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 200, 90);
            B.Statement = 2542;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_cx - 76f * v4_s - 12f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_cy - 20f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt(24f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt(24f * v4_s), 0);
            B.Statement = 2543;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_cx + 57f * v4_s - 12f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_cy - 22f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt(24f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt(24f * v4_s), 0);
            L1: ;
            B.Statement = 2544;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, P.g_picback, global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_cx - 76f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_cy - 20f * v4_s), 0);
            B.Statement = 2545;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, P.g_picfloor, v0_cx, v1_cy, 0);
            B.Statement = 2546;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, P.g_piccab, global::Bolt.Blitz.BlitzConvert.ToInt((float)v0_cx + 63f * v4_s), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_cy - 28f * v4_s), 0);
            B.Statement = 2547;
            P.F_tiercolor(P.g_upwheels);
            v10_k = -1;
            goto L2;
            L3: ;
            v11_x = v0_cx + v10_k * v5_wx;
            v12_y = v1_cy + v6_wy;
            B.Statement = 2551;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 40, 40, 44);
            B.Statement = 2552;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, v11_x - v9_wr, v12_y - v9_wr, v9_wr * 2, v9_wr * 2, 1);
            B.Statement = 2553;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_tcr * 0.6f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_tcg * 0.6f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_tcb * 0.6f));
            B.Statement = 2554;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v11_x - (float)v9_wr * 0.62f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v12_y - (float)v9_wr * 0.62f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_wr * 1.24f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_wr * 1.24f), 1);
            B.Statement = 2555;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, P.g_tcr, P.g_tcg, P.g_tcb);
            B.Statement = 2556;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v11_x - (float)v9_wr * 0.5f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v12_y - (float)v9_wr * 0.5f), v9_wr, v9_wr, 1);
            B.Statement = 2557;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 40, 40, 50);
            v13_i = 0;
            goto L4;
            L5: ;
            v14_a = v2_wang + (float)(v13_i * 90);
            B.Statement = 2560;
            t17 = global::Bolt.Blitz.BlitzConvert.ToInt(P.Seq(t15 = global::Bolt.Blitz.MathCommands.Cos(v14_a) * (float)v9_wr * 0.5f, (float)v11_x + t15));
            t18 = global::Bolt.Blitz.BlitzConvert.ToInt(P.Seq(t16 = global::Bolt.Blitz.MathCommands.Sin(v14_a) * (float)v9_wr * 0.5f, (float)v12_y + t16));
            t19 = v12_y;
            t20 = v11_x;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, t20, t19, t17, t18);
            B.Statement = 2561;
            t23 = global::Bolt.Blitz.BlitzConvert.ToInt(P.Seq(t21 = global::Bolt.Blitz.MathCommands.Cos(v14_a) * (float)v9_wr * 0.5f, (float)(v11_x + 1) + t21));
            t24 = global::Bolt.Blitz.BlitzConvert.ToInt(P.Seq(t22 = global::Bolt.Blitz.MathCommands.Sin(v14_a) * (float)v9_wr * 0.5f, (float)v12_y + t22));
            t25 = v12_y;
            t26 = v11_x + 1;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, t26, t25, t23, t24);
            v13_i = v13_i + 1;
            L4: ;
            if (!(v13_i > 3)) goto L5;
            B.Statement = 2563;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 90, 90, 100);
            B.Statement = 2564;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v11_x - (float)v9_wr * 0.16f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v12_y - (float)v9_wr * 0.16f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_wr * 0.32f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_wr * 0.32f), 1);
            if (!(v3_hi == 0)) goto L6;
            B.Statement = 2566;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 200, 90);
            B.Statement = 2567;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, v11_x - v9_wr - 3, v12_y - v9_wr - 3, v9_wr * 2 + 6, v9_wr * 2 + 6, 0);
            B.Statement = 2568;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, v11_x - v9_wr - 4, v12_y - v9_wr - 4, v9_wr * 2 + 8, v9_wr * 2 + 8, 0);
            L6: ;
            v10_k = v10_k + 2;
            L2: ;
            if (!(v10_k > 1)) goto L3;
            return t27;
        }
    }

    public static int F_logoscreen()
    {
        unchecked
        {
            int v0_f = default;
            int v1_cx = default;
            int v2_cy = default;
            int v3_s = default;
            float v4_p = default;
            int v5_by2 = default;
            int v6_k = default;
            float v7_a = default;
            float t8 = default;
            int t9 = default;
            int t10 = default;
            int t11 = default;
            int t12 = default;
            int t13 = default;
            int t14 = default;
            float t15 = default;
            int t16 = default;
            v0_f = default(int);
            v1_cx = default(int);
            v2_cy = default(int);
            v3_s = default(int);
            v4_p = default(float);
            v5_by2 = default(int);
            v6_k = default(int);
            v7_a = default(float);
            t16 = default(int);
            v0_f = 0;
            if (!(P.g_autotest != 0)) goto L0;
            v0_f = 100;
            L0: ;
            P.g_scrframes = 0;
            B.Statement = 2574;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            L1: ;
            B.Statement = 2576;
            P.F_drawgradient(8, 10, 24, 22, 30, 60);
            v1_cx = P.g_gw >> 1;
            v2_cy = P.g_gh >> 1;
            B.Statement = 2579;
            v3_s = global::Bolt.Blitz.BlitzConvert.ToInt(170f * P.F_uiscale());
            B.Statement = 2580;
            v4_p = P.F_clampf((float)v0_f / 22f, 0f, 1f);
            v5_by2 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v2_cy - (float)v3_s * 0.85f - (1f - v4_p) * (1f - v4_p) * (float)P.g_gh * 0.7f);
            if (!(((v0_f >= 22 ? 1 : 0) & (v0_f < 30 ? 1 : 0)) != 0)) goto L2;
            B.Statement = 2583;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 230, 240, 255);
            B.Statement = 2584;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 0, 0, P.g_gw, P.g_gh, 1);
            L2: ;
            if (!(v0_f >= 22)) goto L3;
            B.Statement = 2586;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 60, 90, 160);
            v6_k = 0;
            goto L4;
            L5: ;
            v7_a = (float)(v6_k * 30 + v0_f * 2);
            B.Statement = 2589;
            t9 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v5_by2 + (float)v3_s * 0.5f + global::Bolt.Blitz.MathCommands.Sin(v7_a) * (float)v3_s * 1.3f);
            t10 = global::Bolt.Blitz.BlitzConvert.ToInt(P.Seq(t8 = global::Bolt.Blitz.MathCommands.Cos(v7_a) * (float)v3_s * 1.3f, (float)v1_cx + t8));
            t11 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v5_by2 + (float)v3_s * 0.5f);
            t12 = v1_cx;
            global::Bolt.Blitz.DrawCommands.Line(B.Runtime, t12, t11, t10, t9);
            v6_k = v6_k + 1;
            L4: ;
            if (!(v6_k > 11)) goto L5;
            B.Statement = 2591;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 8, 10, 24);
            B.Statement = 2592;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_cx - (float)v3_s * 0.75f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v5_by2 - (float)v3_s * 0.1f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v3_s * 1.5f), global::Bolt.Blitz.BlitzConvert.ToInt((float)v3_s * 1.2f), 1);
            L3: ;
            B.Statement = 2593;
            P.F_drawbolt(v1_cx - (v3_s >> 1) + 5, v5_by2 + 6, v3_s, 20, 30, 80);
            B.Statement = 2594;
            P.F_drawbolt(v1_cx - (v3_s >> 1), v5_by2, v3_s, 255, 214, 60);
            if (!(v0_f > 30)) goto L6;
            B.Statement = 2596;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fonttitle);
            B.Statement = 2597;
            P.F_shadowtext(v1_cx, global::Bolt.Blitz.BlitzConvert.ToInt((float)v2_cy + (float)v3_s * 0.2f), "BOLT", 255, 255, 255, 1);
            B.Statement = 2598;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmenu);
            B.Statement = 2599;
            t13 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v2_cy + (float)v3_s * 0.2f + 125f * B.At(P.F_uiscale(), 2599));
            t14 = v1_cx;
            P.F_shadowtext(t14, t13, "Made with Bolt", 170, 190, 235, 1);
            L6: ;
            B.Statement = 2600;
            if (!(P.F_autostep("01-logo") != 0)) goto L7;
            goto L8;
            L7: ;
            B.Statement = 2602;
            P.F_endframe();
            v0_f = v0_f + 1;
            B.Statement = 2604;
            if (!(((v0_f > 130 ? 1 : 0) | P.F_anykey()) != 0)) goto L9;
            goto L8;
            L9: ;
            goto L1;
            L8: ;
            return t16;
        }
    }

    public static int F_authorscreen()
    {
        unchecked
        {
            int v0_f = default;
            float v1_sc = default;
            float t2 = default;
            int v3_x = default;
            int t4 = default;
            v0_f = default(int);
            v1_sc = default(float);
            v3_x = default(int);
            t4 = default(int);
            v0_f = 0;
            if (!(P.g_autotest != 0)) goto L0;
            v0_f = 90;
            L0: ;
            P.g_scrframes = 0;
            B.Statement = 2610;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            L1: ;
            B.Statement = 2612;
            P.F_drawgradient(255, 190, 110, 255, 235, 190);
            B.Statement = 2613;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 110, 170, 90);
            B.Statement = 2614;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, -200, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.62f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gw * 0.9f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.9f), 1);
            B.Statement = 2615;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 80, 140, 70);
            B.Statement = 2616;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gw * 0.3f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.72f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gw * 1f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.9f), 1);
            B.Statement = 2617;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 90, 70, 50);
            B.Statement = 2618;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 0, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.93f), P.g_gw, P.g_gh, 1);
            B.Statement = 2619;
            v1_sc = P.F_uiscale();
            B.Statement = 2620;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmenu);
            B.Statement = 2621;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.3f), "A game by", 90, 50, 20, 1);
            B.Statement = 2622;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontbig);
            B.Statement = 2623;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.3f + 50f * v1_sc), "Sviatoslav Kolesnyk", 255, 255, 255, 1);
            B.Statement = 2624;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            B.Statement = 2625;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.3f + 125f * v1_sc), "Written in Blitz BASIC for the Bolt engine", 90, 50, 20, 1);
            B.Statement = 2626;
            v3_x = global::Bolt.Blitz.BlitzConvert.ToInt(P.Seq(t2 = 0.1f + 0.8f * P.F_clampf((float)v0_f / 130f, 0f, 1f), (float)P.g_gw * t2));
            B.Statement = 2627;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 190, 60, 50);
            B.Statement = 2628;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v3_x - 40, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.93f - 34f), 80, 12, 1);
            B.Statement = 2629;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 200, 64, 52);
            B.Statement = 2630;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v3_x + 40, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.93f - 56f), 17, 34, 1);
            B.Statement = 2631;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 30, 30, 34);
            B.Statement = 2632;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, v3_x - 34, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.93f - 22f), 24, 24, 1);
            B.Statement = 2633;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, v3_x + 14, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.93f - 22f), 24, 24, 1);
            B.Statement = 2634;
            if (!(P.F_autostep("02-author") != 0)) goto L2;
            goto L3;
            L2: ;
            B.Statement = 2636;
            P.F_endframe();
            v0_f = v0_f + 1;
            B.Statement = 2638;
            if (!(((v0_f > 130 ? 1 : 0) | P.F_anykey()) != 0)) goto L4;
            goto L3;
            L4: ;
            goto L1;
            L3: ;
            return t4;
        }
    }

    public static int F_drawloading(string v0_msg, float v1_frac)
    {
        unchecked
        {
            float v2_sc = default;
            int v3_bw = default;
            int v4_bh = default;
            int v5_x = default;
            int v6_y = default;
            float t7 = default;
            int t8 = default;
            int t9 = default;
            int t10 = default;
            int t11 = default;
            float t12 = default;
            int t13 = default;
            v2_sc = default(float);
            v3_bw = default(int);
            v4_bh = default(int);
            v5_x = default(int);
            v6_y = default(int);
            t13 = default(int);
            B.Statement = 2640;
            P.F_drawgradient(18, 24, 44, 40, 56, 90);
            B.Statement = 2641;
            v2_sc = P.F_uiscale();
            B.Statement = 2642;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fonttitle);
            B.Statement = 2643;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.28f), "CARGO HILL", 255, 200, 90, 1);
            v3_bw = global::Bolt.Blitz.BlitzConvert.ToInt(560f * v2_sc);
            v4_bh = global::Bolt.Blitz.BlitzConvert.ToInt(26f * v2_sc);
            v5_x = (P.g_gw >> 1) - (v3_bw >> 1);
            v6_y = global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.62f);
            B.Statement = 2648;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 10, 12, 20);
            B.Statement = 2649;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v5_x - 4, v6_y - 4, v3_bw + 8, v4_bh + 8, 1);
            B.Statement = 2650;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 60, 70, 90);
            B.Statement = 2651;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v5_x, v6_y, v3_bw, v4_bh, 1);
            B.Statement = 2652;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 170, 60);
            B.Statement = 2653;
            t8 = global::Bolt.Blitz.BlitzConvert.ToInt(P.Seq(t7 = B.At(P.F_clampf(v1_frac, 0f, 1f), 2653), (float)v3_bw * t7));
            t9 = v4_bh;
            t10 = v6_y;
            t11 = v5_x;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, t11, t10, t8, t9, 1);
            B.Statement = 2654;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            B.Statement = 2655;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)(v6_y + v4_bh) + 14f * v2_sc), v0_msg, 210, 220, 240, 1);
            if (!(((P.g_loadshotdone == 0 ? 1 : 0) & (!(v1_frac < 0.5f) ? 1 : 0)) != 0)) goto L0;
            B.Statement = 2657;
            P.F_shot("03-loading");
            P.g_loadshotdone = 1;
            L0: ;
            if (!(P.g_autotest != 0)) goto L1;
            B.Statement = 2660;
            global::Bolt.Blitz.GraphicsCommands.Flip(B.Runtime, 0);
            goto L2;
            L1: ;
            B.Statement = 2661;
            global::Bolt.Blitz.GraphicsCommands.Flip(B.Runtime, 1);
            L2: ;
            return t13;
        }
    }

    public static int F_nextleveltoplay()
    {
        unchecked
        {
            int v0_i = default;
            int t1 = default;
            v0_i = default(int);
            t1 = default(int);
            v0_i = 1;
            goto L0;
            L1: ;
            B.Statement = 2663;
            if (!(P.a_bestmedal[v0_i] == 0)) goto L2;
            t1 = v0_i;
            goto L3;
            L2: ;
            v0_i = v0_i + 1;
            L0: ;
            if (!(v0_i > P.g_unlocked)) goto L1;
            t1 = P.g_unlocked;
            goto L3;
            L3: ;
            return t1;
        }
    }

    public static int F_mainmenu()
    {
        unchecked
        {
            float v0_sc = default;
            int v1_pw = default;
            float t2 = default;
            int v3_ph = default;
            int v4_px = default;
            int v5_py = default;
            int v6_n = default;
            string t7 = default;
            int t8 = default;
            int t9 = default;
            string t10 = default;
            int t11 = default;
            v0_sc = default(float);
            v1_pw = default(int);
            v3_ph = default(int);
            v4_px = default(int);
            v5_py = default(int);
            v6_n = default(int);
            t11 = default(int);
            B.Statement = 2667;
            P.F_playtune("country/menu.mp3");
            B.Statement = 2668;
            v0_sc = P.F_uiscale();
            B.Statement = 2669;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            P.g_scrframes = 0;
            L0: ;
            B.Statement = 2672;
            P.F_drawback();
            B.Statement = 2673;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 14, 18, 28);
            B.Statement = 2674;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 0, global::Bolt.Blitz.BlitzConvert.ToInt(22f * v0_sc), P.g_gw, global::Bolt.Blitz.BlitzConvert.ToInt(150f * v0_sc), 1);
            B.Statement = 2675;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 170, 60);
            B.Statement = 2676;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 0, global::Bolt.Blitz.BlitzConvert.ToInt(22f * v0_sc), P.g_gw, 4, 1);
            B.Statement = 2677;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 0, global::Bolt.Blitz.BlitzConvert.ToInt(22f * v0_sc + 150f * v0_sc - 4f), P.g_gw, 4, 1);
            B.Statement = 2678;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fonttitle);
            B.Statement = 2679;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt(36f * v0_sc), "CARGO HILL", 255, 200, 90, 1);
            B.Statement = 2680;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            B.Statement = 2681;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt(142f * v0_sc), "Deliver the goods. Mind the bumps.", 200, 215, 240, 1);
            P.g_menucount = 6;
            B.Statement = 2683;
            P.a_menuitem[0] = "Play";
            B.Statement = 2684;
            P.a_menuitem[1] = "Level select";
            B.Statement = 2685;
            P.a_menuitem[2] = "Garage";
            B.Statement = 2686;
            P.a_menuitem[3] = "Settings";
            B.Statement = 2687;
            P.a_menuitem[4] = "Credits";
            B.Statement = 2688;
            P.a_menuitem[5] = "Quit";
            v1_pw = global::Bolt.Blitz.BlitzConvert.ToInt(420f * v0_sc);
            B.Statement = 2690;
            v3_ph = global::Bolt.Blitz.BlitzConvert.ToInt(P.Seq(t2 = 40f * v0_sc, (float)P.F_menuheight() + t2));
            v4_px = global::Bolt.Blitz.BlitzConvert.ToInt((float)(P.g_gw - v1_pw) - 80f * v0_sc);
            v5_py = global::Bolt.Blitz.BlitzConvert.ToInt(200f * v0_sc);
            B.Statement = 2693;
            P.F_panel(v4_px, v5_py, v1_pw, v3_ph);
            B.Statement = 2694;
            P.g_mainsel = P.F_menunav(P.g_mainsel, P.g_menucount);
            B.Statement = 2695;
            P.F_menudraw(v4_px + (v1_pw >> 1), global::Bolt.Blitz.BlitzConvert.ToInt((float)v5_py + 20f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v1_pw - 40f * v0_sc), P.g_mainsel);
            B.Statement = 2696;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            B.Statement = 2697;
            v6_n = P.F_nextleveltoplay();
            B.Statement = 2698;
            t7 = "Next: " + global::Bolt.Blitz.BlitzConvert.ToString(v6_n) + ". " + B.At(P.F_leveltitle(v6_n), 2698);
            t8 = global::Bolt.Blitz.BlitzConvert.ToInt((float)(v5_py + v3_ph) + 14f * v0_sc);
            t9 = v4_px + (v1_pw >> 1);
            P.F_shadowtext(t9, t8, t7, 255, 235, 170, 1);
            B.Statement = 2699;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fonttiny);
            B.Statement = 2700;
            P.F_shadowtext(P.g_gw >> 1, P.g_gh - 28, "Up/Down choose   Enter select   Esc back     A game by Sviatoslav Kolesnyk, made with Bolt", 190, 200, 220, 1);
            B.Statement = 2701;
            if (!(P.F_autostep("04-menu") != 0)) goto L1;
            t11 = 0;
            goto L2;
            L1: ;
            B.Statement = 2703;
            P.F_endframe();
            if (!(P.g_menuact == 2)) goto L3;
            B.Statement = 2705;
            P.F_playsfx(P.g_sndback, 1f);
            t11 = -1;
            goto L2;
            L3: ;
            if (!(P.g_menuact == 1)) goto L4;
            B.Statement = 2708;
            P.F_playsfx(P.g_sndclick, 1f);
            t11 = P.g_mainsel + 1;
            goto L2;
            L4: ;
            goto L0;
            L2: ;
            return t11;
        }
    }

    public static int F_levelselect()
    {
        unchecked
        {
            float v0_sc = default;
            int v1_sel = default;
            int v2_mx = default;
            int v3_gap = default;
            int v4_top = default;
            int v5_cw = default;
            int v6_ch = default;
            int v7_i = default;
            int v8_n = default;
            int v9_x = default;
            int v10_y = default;
            int v11_locked = default;
            int t12 = default;
            string t13 = default;
            int t14 = default;
            string t15 = default;
            int t16 = default;
            int t17 = default;
            int t18 = default;
            int t19 = default;
            string t20 = default;
            int t21 = default;
            int t22 = default;
            string t23 = default;
            int t24 = default;
            int t25 = default;
            string t26 = default;
            int t27 = default;
            int t28 = default;
            int t29 = default;
            int v30_lf = default;
            int v31_rt = default;
            int v32_up = default;
            int v33_dn = default;
            int v34_ok = default;
            v0_sc = default(float);
            v1_sel = default(int);
            v2_mx = default(int);
            v3_gap = default(int);
            v4_top = default(int);
            v5_cw = default(int);
            v6_ch = default(int);
            v7_i = default(int);
            v8_n = default(int);
            v9_x = default(int);
            v10_y = default(int);
            v11_locked = default(int);
            t29 = default(int);
            v30_lf = default(int);
            v31_rt = default(int);
            v32_up = default(int);
            v33_dn = default(int);
            v34_ok = default(int);
            B.Statement = 2710;
            P.F_playtune("country/menu.mp3");
            B.Statement = 2711;
            v0_sc = P.F_uiscale();
            B.Statement = 2712;
            v1_sel = P.F_nextleveltoplay() - 1;
            B.Statement = 2713;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            P.g_scrframes = 0;
            L0: ;
            B.Statement = 2716;
            P.F_drawback();
            v2_mx = global::Bolt.Blitz.BlitzConvert.ToInt(70f * v0_sc);
            v3_gap = global::Bolt.Blitz.BlitzConvert.ToInt(22f * v0_sc);
            v4_top = global::Bolt.Blitz.BlitzConvert.ToInt(140f * v0_sc);
            v5_cw = P.g_gw - 2 * v2_mx - 3 * v3_gap >> 2;
            v6_ch = global::Bolt.Blitz.BlitzConvert.ToInt(235f * v0_sc);
            B.Statement = 2722;
            P.F_panel(global::Bolt.Blitz.BlitzConvert.ToInt((float)v2_mx - 24f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt(24f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)(P.g_gw - 2 * v2_mx) + 48f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh - 48f * v0_sc));
            B.Statement = 2723;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontbig);
            B.Statement = 2724;
            P.F_shadowtext(v2_mx, global::Bolt.Blitz.BlitzConvert.ToInt(40f * v0_sc), "Select level", 255, 200, 90, 0);
            B.Statement = 2725;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            B.Statement = 2726;
            P.F_shadowtext(P.g_gw - v2_mx, global::Bolt.Blitz.BlitzConvert.ToInt(52f * v0_sc), "Coins " + global::Bolt.Blitz.BlitzConvert.ToString(P.g_coins), 255, 220, 90, 2);
            v7_i = 0;
            goto L1;
            L2: ;
            v8_n = v7_i + 1;
            B.Statement = 2729;
            v9_x = v2_mx + B.Modulo(v7_i, 4) * (v5_cw + v3_gap);
            v10_y = v4_top + (v7_i >> 2) * (v6_ch + v3_gap);
            v11_locked = v8_n > P.g_unlocked ? 1 : 0;
            if (!(v11_locked != 0)) goto L3;
            B.Statement = 2733;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 34, 38, 46);
            B.Statement = 2734;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v9_x, v10_y, v5_cw, v6_ch, 1);
            goto L4;
            L3: ;
            B.Statement = 2735;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 44, 56, 78);
            B.Statement = 2736;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v9_x, v10_y, v5_cw, v6_ch, 1);
            L4: ;
            if (!(v7_i == v1_sel)) goto L5;
            B.Statement = 2738;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 170, 60);
            B.Statement = 2739;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v9_x - 3, v10_y - 3, v5_cw + 6, v6_ch + 6, 0);
            B.Statement = 2740;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v9_x - 2, v10_y - 2, v5_cw + 4, v6_ch + 4, 0);
            B.Statement = 2741;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v9_x - 1, v10_y - 1, v5_cw + 2, v6_ch + 2, 0);
            goto L6;
            L5: ;
            B.Statement = 2742;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 80, 90, 110);
            B.Statement = 2743;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v9_x, v10_y, v5_cw, v6_ch, 0);
            L6: ;
            B.Statement = 2744;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontbig);
            if (!(v11_locked != 0)) goto L7;
            B.Statement = 2746;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 110, 116, 130);
            goto L8;
            L7: ;
            B.Statement = 2747;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 235, 170);
            L8: ;
            B.Statement = 2748;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_x + 16f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y + 10f * v0_sc), "" + global::Bolt.Blitz.BlitzConvert.ToString(v8_n), 0, 0);
            B.Statement = 2749;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            if (!(v11_locked != 0)) goto L9;
            B.Statement = 2751;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 120, 126, 140);
            B.Statement = 2752;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_x + 16f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y + 90f * v0_sc), "Locked", 0, 0);
            B.Statement = 2753;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 120, 126, 140);
            B.Statement = 2754;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)(v9_x + v5_cw) - 58f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y + 30f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt(30f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt(24f * v0_sc), 1);
            B.Statement = 2755;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)(v9_x + v5_cw) - 54f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y + 14f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt(22f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt(26f * v0_sc), 0);
            goto L10;
            L9: ;
            B.Statement = 2756;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 235, 240, 250);
            B.Statement = 2757;
            t12 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y + 74f * v0_sc);
            t13 = B.At(P.F_leveltitle(v8_n), 2757);
            t14 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_x + 16f * v0_sc);
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, t14, t12, t13, 0, 0);
            B.Statement = 2758;
            t16 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y + 44f * v0_sc);
            t17 = global::Bolt.Blitz.BlitzConvert.ToInt(24f * v0_sc);
            t18 = P.a_bestmedal[v8_n];
            t19 = global::Bolt.Blitz.BlitzConvert.ToInt((float)(v9_x + v5_cw) - 40f * v0_sc);
            P.F_medaldot(t19, t16, t17, t18);
            B.Statement = 2759;
            if (!(P.a_bestmedal[v8_n] > 0)) goto L11;
            B.Statement = 2760;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 235, 170);
            B.Statement = 2761;
            t20 = "Best  " + B.At(P.F_formattime(P.a_besttime[v8_n]), 2761);
            t21 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y + 116f * v0_sc);
            t22 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_x + 16f * v0_sc);
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, t22, t21, t20, 0, 0);
            B.Statement = 2762;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 200, 210, 225);
            B.Statement = 2763;
            t23 = "Cargo  " + global::Bolt.Blitz.BlitzConvert.ToString(P.a_bestcargo[v8_n]);
            t24 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y + 148f * v0_sc);
            t25 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_x + 16f * v0_sc);
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, t25, t24, t23, 0, 0);
            B.Statement = 2764;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 200, 210, 225);
            B.Statement = 2765;
            t26 = B.At(P.F_medalname(P.a_bestmedal[v8_n]), 2765) + " medal";
            t27 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y + 180f * v0_sc);
            t28 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_x + 16f * v0_sc);
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, t28, t27, t26, 0, 0);
            goto L12;
            L11: ;
            B.Statement = 2766;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 150, 160, 180);
            B.Statement = 2767;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_x + 16f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y + 116f * v0_sc), "Not played yet", 0, 0);
            L12: ;
            L10: ;
            v7_i = v7_i + 1;
            L1: ;
            if (!(v7_i > 7)) goto L2;
            B.Statement = 2769;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fonttiny);
            B.Statement = 2770;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh - 56f * v0_sc), "Arrows choose   Enter play   Esc back", 190, 200, 220, 1);
            B.Statement = 2771;
            if (!(P.F_autostep("05-levels") != 0)) goto L13;
            t29 = 0;
            goto L14;
            L13: ;
            B.Statement = 2773;
            P.F_endframe();
            B.Statement = 2774;
            v30_lf = global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 203) + global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 30);
            B.Statement = 2775;
            v31_rt = global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 205) + global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 32);
            B.Statement = 2776;
            v32_up = global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 200) + global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 17);
            B.Statement = 2777;
            v33_dn = global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 208) + global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 31);
            B.Statement = 2778;
            v34_ok = global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 28) + global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 57) + global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 156);
            if (!(((v30_lf > 0 ? 1 : 0) & (v1_sel > 0 ? 1 : 0)) != 0)) goto L15;
            v1_sel = v1_sel - 1;
            B.Statement = 2781;
            P.F_playsfx(P.g_sndmove, 0.6f);
            L15: ;
            if (!(((v31_rt > 0 ? 1 : 0) & (v1_sel < 7 ? 1 : 0)) != 0)) goto L16;
            v1_sel = v1_sel + 1;
            B.Statement = 2784;
            P.F_playsfx(P.g_sndmove, 0.6f);
            L16: ;
            if (!(((v32_up > 0 ? 1 : 0) & (v1_sel >= 4 ? 1 : 0)) != 0)) goto L17;
            v1_sel = v1_sel - 4;
            B.Statement = 2787;
            P.F_playsfx(P.g_sndmove, 0.6f);
            L17: ;
            if (!(((v33_dn > 0 ? 1 : 0) & (v1_sel < 4 ? 1 : 0)) != 0)) goto L18;
            v1_sel = v1_sel + 4;
            B.Statement = 2790;
            P.F_playsfx(P.g_sndmove, 0.6f);
            L18: ;
            B.Statement = 2791;
            if (!(global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 1) != 0)) goto L19;
            B.Statement = 2792;
            P.F_playsfx(P.g_sndback, 1f);
            t29 = 0;
            goto L14;
            L19: ;
            if (!(v34_ok > 0)) goto L20;
            if (!(v1_sel + 1 <= P.g_unlocked)) goto L21;
            B.Statement = 2796;
            P.F_playsfx(P.g_sndclick, 1f);
            t29 = v1_sel + 1;
            goto L14;
            L21: ;
            B.Statement = 2798;
            P.F_playsfx(P.g_sndback, 1f);
            L20: ;
            goto L0;
            L14: ;
            return t29;
        }
    }

    public static int F_garagescreen()
    {
        unchecked
        {
            float v0_sc = default;
            int v1_sel = default;
            string v2_msg = default;
            int v3_msgt = default;
            int v4_fr = default;
            int v5_autocoins = default;
            int v6_autow = default;
            int v7_autos = default;
            int v8_autoe = default;
            int v9_x0 = default;
            int v10_y0 = default;
            int v11_pw = default;
            int v12_ph = default;
            int v13_picx = default;
            int v14_picy = default;
            int v15_rx = default;
            int v16_rw = default;
            int v17_rh = default;
            int v18_i = default;
            int v19_ry = default;
            int v20_l = default;
            int t21 = default;
            string t22 = default;
            int t23 = default;
            string t24 = default;
            int v25_k = default;
            string t26 = default;
            int t27 = default;
            int t28 = default;
            int t29 = default;
            string t30 = default;
            int t31 = default;
            int t32 = default;
            int t33 = default;
            int t34 = default;
            int t35 = default;
            int v36_by3 = default;
            int t37 = default;
            int t38 = default;
            int t39 = default;
            int t40 = default;
            v0_sc = default(float);
            v1_sel = default(int);
            v2_msg = "";
            v3_msgt = default(int);
            v4_fr = default(int);
            v5_autocoins = default(int);
            v6_autow = default(int);
            v7_autos = default(int);
            v8_autoe = default(int);
            v9_x0 = default(int);
            v10_y0 = default(int);
            v11_pw = default(int);
            v12_ph = default(int);
            v13_picx = default(int);
            v14_picy = default(int);
            v15_rx = default(int);
            v16_rw = default(int);
            v17_rh = default(int);
            v18_i = default(int);
            v19_ry = default(int);
            v20_l = default(int);
            v25_k = default(int);
            v36_by3 = default(int);
            t40 = default(int);
            B.Statement = 2799;
            P.F_playtune("country/menu.mp3");
            B.Statement = 2800;
            v0_sc = P.F_uiscale();
            v1_sel = 0;
            v2_msg = "";
            v3_msgt = 0;
            v4_fr = 0;
            v5_autocoins = P.g_coins;
            v6_autow = P.g_upwheels;
            v7_autos = P.g_upsprings;
            v8_autoe = P.g_upengine;
            if (!(P.g_autotest != 0)) goto L0;
            P.g_coins = 150;
            P.g_upwheels = 1;
            P.g_upsprings = 2;
            P.g_upengine = 0;
            L0: ;
            B.Statement = 2814;
            P.F_cartpicinit(2f * v0_sc);
            B.Statement = 2815;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            P.g_scrframes = 0;
            L1: ;
            B.Statement = 2818;
            P.F_drawback();
            v9_x0 = global::Bolt.Blitz.BlitzConvert.ToInt(40f * v0_sc);
            v10_y0 = global::Bolt.Blitz.BlitzConvert.ToInt(30f * v0_sc);
            v11_pw = global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gw - 80f * v0_sc);
            v12_ph = global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh - 60f * v0_sc);
            B.Statement = 2823;
            P.F_panel(v9_x0, v10_y0, v11_pw, v12_ph);
            B.Statement = 2824;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontbig);
            B.Statement = 2825;
            P.F_shadowtext(global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_x0 + 30f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y0 + 18f * v0_sc), "Garage", 255, 200, 90, 0);
            B.Statement = 2826;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, P.g_imgcoin, global::Bolt.Blitz.BlitzConvert.ToInt((float)(v9_x0 + v11_pw) - 150f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y0 + 40f * v0_sc), 0);
            B.Statement = 2827;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmenu);
            B.Statement = 2828;
            P.F_shadowtext(global::Bolt.Blitz.BlitzConvert.ToInt((float)(v9_x0 + v11_pw) - 124f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y0 + 24f * v0_sc), "" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_coins), 255, 220, 90, 0);
            v13_picx = global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_x0 + 300f * v0_sc);
            v14_picy = global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y0 + 300f * v0_sc);
            B.Statement = 2831;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 40, 52, 74);
            B.Statement = 2832;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_x0 + 30f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y0 + 110f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt(540f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt(400f * v0_sc), 1);
            B.Statement = 2833;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 70, 100, 70);
            B.Statement = 2834;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_x0 + 30f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v14_picy + 128f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt(540f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt(400f * v0_sc - ((float)v14_picy + 128f * v0_sc - (float)v10_y0 - 110f * v0_sc)), 1);
            B.Statement = 2835;
            P.F_cartpicdraw(v13_picx, v14_picy, (float)(v4_fr * 3), v1_sel);
            v15_rx = global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_x0 + 610f * v0_sc);
            v16_rw = global::Bolt.Blitz.BlitzConvert.ToInt((float)v11_pw - 640f * v0_sc);
            v17_rh = global::Bolt.Blitz.BlitzConvert.ToInt(118f * v0_sc);
            P.g_menucount = 4;
            B.Statement = 2840;
            v1_sel = P.F_menunav(v1_sel, P.g_menucount);
            v18_i = 0;
            goto L2;
            L3: ;
            v19_ry = global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y0 + 110f * v0_sc + (float)v18_i * ((float)v17_rh + 12f * v0_sc));
            B.Statement = 2843;
            v20_l = P.F_upget(v18_i);
            if (!(v18_i == v1_sel)) goto L4;
            B.Statement = 2845;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 52, 66, 94);
            goto L5;
            L4: ;
            B.Statement = 2846;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 36, 44, 62);
            L5: ;
            B.Statement = 2847;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v15_rx, v19_ry, v16_rw, v17_rh, 1);
            if (!(v18_i == v1_sel)) goto L6;
            B.Statement = 2849;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 170, 60);
            goto L7;
            L6: ;
            B.Statement = 2850;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 80, 90, 110);
            L7: ;
            B.Statement = 2851;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v15_rx, v19_ry, v16_rw, v17_rh, 0);
            if (!(v18_i == v1_sel)) goto L8;
            B.Statement = 2853;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v15_rx + 1, v19_ry + 1, v16_rw - 2, v17_rh - 2, 0);
            L8: ;
            B.Statement = 2854;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmenu);
            B.Statement = 2855;
            t21 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v19_ry + 8f * v0_sc);
            t22 = B.At(P.F_upname(v18_i), 2855);
            t23 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v15_rx + 16f * v0_sc);
            P.F_shadowtext(t23, t21, t22, 255, 240, 200, 0);
            B.Statement = 2856;
            P.F_tiercolor(v20_l);
            v25_k = 0;
            goto L9;
            L10: ;
            if (!(v25_k < v20_l)) goto L11;
            B.Statement = 2859;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, P.g_tcr, P.g_tcg, P.g_tcb);
            goto L12;
            L11: ;
            B.Statement = 2860;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 70, 76, 92);
            L12: ;
            B.Statement = 2861;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)(v15_rx + v16_rw) - 120f * v0_sc + (float)(v25_k * 34) * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v19_ry + 16f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt(22f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt(22f * v0_sc), 1);
            B.Statement = 2862;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 20, 24, 34);
            B.Statement = 2863;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)(v15_rx + v16_rw) - 120f * v0_sc + (float)(v25_k * 34) * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v19_ry + 16f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt(22f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt(22f * v0_sc), 0);
            v25_k = v25_k + 1;
            L9: ;
            if (!(v25_k > 2)) goto L10;
            B.Statement = 2865;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            B.Statement = 2866;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 215, 225, 240);
            B.Statement = 2867;
            t26 = B.At(P.F_uptext(v18_i, v20_l), 2867);
            t27 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v19_ry + 52f * v0_sc);
            t28 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v15_rx + 16f * v0_sc);
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, t28, t27, t26, 0, 0);
            if (!(v20_l >= 3)) goto L13;
            B.Statement = 2869;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 120, 220, 130);
            B.Statement = 2870;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v15_rx + 16f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v19_ry + 82f * v0_sc), "MAX", 0, 0);
            goto L14;
            L13: ;
            B.Statement = 2871;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, P.g_imgcoin, global::Bolt.Blitz.BlitzConvert.ToInt((float)v15_rx + 30f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v19_ry + 96f * v0_sc), 0);
            B.Statement = 2872;
            if (!P.Seq(t29 = P.F_upcost(v20_l), P.g_coins >= t29)) goto L15;
            B.Statement = 2873;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 220, 90);
            goto L16;
            L15: ;
            B.Statement = 2874;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 240, 100, 90);
            L16: ;
            B.Statement = 2875;
            t30 = "" + global::Bolt.Blitz.BlitzConvert.ToString(B.At(P.F_upcost(v20_l), 2875));
            t31 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v19_ry + 84f * v0_sc);
            t32 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v15_rx + 50f * v0_sc);
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, t32, t31, t30, 0, 0);
            if (!(v18_i == v1_sel)) goto L17;
            B.Statement = 2877;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 190, 200, 220);
            B.Statement = 2878;
            t34 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v19_ry + 84f * v0_sc);
            t35 = global::Bolt.Blitz.BlitzConvert.ToInt((float)(v15_rx + v16_rw) - 16f * v0_sc - (float)global::Bolt.Blitz.TextCommands.StringWidth(B.Runtime, "Enter to buy"));
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, t35, t34, "Enter to buy", 0, 0);
            L17: ;
            L14: ;
            v18_i = v18_i + 1;
            L2: ;
            if (!(v18_i > 2)) goto L3;
            v36_by3 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y0 + 110f * v0_sc + 3f * ((float)v17_rh + 12f * v0_sc));
            if (!(v1_sel == 3)) goto L18;
            B.Statement = 2882;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 170, 60);
            B.Statement = 2883;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v15_rx, v36_by3, v16_rw, global::Bolt.Blitz.BlitzConvert.ToInt(50f * v0_sc), 1);
            B.Statement = 2884;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 40, 24, 8);
            goto L19;
            L18: ;
            B.Statement = 2885;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 36, 44, 62);
            B.Statement = 2886;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v15_rx, v36_by3, v16_rw, global::Bolt.Blitz.BlitzConvert.ToInt(50f * v0_sc), 1);
            B.Statement = 2887;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 80, 90, 110);
            B.Statement = 2888;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, v15_rx, v36_by3, v16_rw, global::Bolt.Blitz.BlitzConvert.ToInt(50f * v0_sc), 0);
            B.Statement = 2889;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 220, 226, 236);
            L19: ;
            B.Statement = 2890;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmenu);
            B.Statement = 2891;
            t37 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v36_by3 + 8f * v0_sc);
            t38 = v15_rx + (v16_rw >> 1) - (global::Bolt.Blitz.TextCommands.StringWidth(B.Runtime, "Back") >> 1);
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, t38, t37, "Back", 0, 0);
            if (!(v3_msgt > 0)) goto L20;
            B.Statement = 2893;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            B.Statement = 2894;
            P.F_shadowtext(global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_x0 + 300f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_y0 + 540f * v0_sc), v2_msg, 255, 235, 170, 1);
            v3_msgt = v3_msgt - 1;
            L20: ;
            B.Statement = 2896;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fonttiny);
            B.Statement = 2897;
            P.F_shadowtext(global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_x0 + 300f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)(v10_y0 + v12_ph) - 30f * v0_sc), "Up/Down choose   Enter buy   Esc back", 190, 200, 220, 1);
            B.Statement = 2898;
            if (!(P.F_autostep("06-garage") != 0)) goto L21;
            goto L22;
            L21: ;
            B.Statement = 2900;
            P.F_endframe();
            v4_fr = v4_fr + 1;
            if (!(P.g_menuact == 2)) goto L23;
            B.Statement = 2903;
            P.F_playsfx(P.g_sndback, 1f);
            goto L22;
            L23: ;
            if (!(P.g_menuact == 1)) goto L24;
            if (!(v1_sel == 3)) goto L25;
            B.Statement = 2907;
            P.F_playsfx(P.g_sndback, 1f);
            goto L22;
            L25: ;
            B.Statement = 2909;
            v20_l = P.F_upget(v1_sel);
            if (!(v20_l >= 3)) goto L26;
            v2_msg = "Already fully upgraded.";
            v3_msgt = 90;
            B.Statement = 2913;
            P.F_playsfx(P.g_sndback, 1f);
            goto L27;
            L26: ;
            B.Statement = 2914;
            if (!P.Seq(t39 = P.F_upcost(v20_l), P.g_coins < t39)) goto L28;
            v2_msg = "Not enough coins.";
            v3_msgt = 90;
            B.Statement = 2917;
            P.F_playsfx(P.g_sndback, 1f);
            goto L29;
            L28: ;
            B.Statement = 2918;
            P.g_coins = P.g_coins - P.F_upcost(v20_l);
            B.Statement = 2919;
            P.F_upset(v1_sel, v20_l + 1);
            B.Statement = 2920;
            P.F_playsfx(P.g_sndbuy, 1f);
            B.Statement = 2921;
            v2_msg = P.F_upname(v1_sel) + " upgraded!";
            v3_msgt = 90;
            B.Statement = 2923;
            P.F_saveprogress();
            L29: ;
            L27: ;
            L24: ;
            goto L1;
            L22: ;
            B.Statement = 2924;
            P.F_cartpicfree();
            if (!(P.g_autotest != 0)) goto L30;
            P.g_coins = v5_autocoins;
            P.g_upwheels = v6_autow;
            P.g_upsprings = v7_autos;
            P.g_upengine = v8_autoe;
            L30: ;
            return t40;
        }
    }

    public static string F_voltext(float v0_v)
    {
        unchecked
        {
            string t1 = default;
            t1 = "";
            t1 = global::Bolt.Blitz.BlitzConvert.ToString(global::Bolt.Blitz.BlitzConvert.ToInt(v0_v * 100f + 0.5f)) + "%";
            goto L0;
            L0: ;
            return t1;
        }
    }

    public static int F_settingsscreen()
    {
        unchecked
        {
            float v0_sc = default;
            int v1_sel = default;
            string v2_note = default;
            int v3_startwin = default;
            int v4_pw = default;
            int v5_ph = default;
            int v6_px = default;
            int v7_py = default;
            int v8_act = default;
            int v9_d = default;
            int v10_rh = default;
            int v11_y = default;
            int v12_i = default;
            int v13_ry = default;
            string v14_lab = default;
            string v15_val = default;
            int t16 = default;
            int t17 = default;
            string t18 = default;
            int t19 = default;
            int t20 = default;
            string t21 = default;
            int t22 = default;
            int t23 = default;
            v0_sc = default(float);
            v1_sel = default(int);
            v2_note = "";
            v3_startwin = default(int);
            v4_pw = default(int);
            v5_ph = default(int);
            v6_px = default(int);
            v7_py = default(int);
            v8_act = default(int);
            v9_d = default(int);
            v10_rh = default(int);
            v11_y = default(int);
            v12_i = default(int);
            v13_ry = default(int);
            v14_lab = "";
            v15_val = "";
            t23 = default(int);
            if (!(P.g_musicfile == "")) goto L0;
            B.Statement = 2932;
            P.F_playtune("country/menu.mp3");
            L0: ;
            B.Statement = 2933;
            v0_sc = P.F_uiscale();
            v1_sel = 0;
            v2_note = "";
            v3_startwin = P.g_winsize;
            B.Statement = 2937;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            P.g_scrframes = 0;
            L1: ;
            B.Statement = 2940;
            P.F_drawback();
            v4_pw = global::Bolt.Blitz.BlitzConvert.ToInt(760f * v0_sc);
            v5_ph = global::Bolt.Blitz.BlitzConvert.ToInt(470f * v0_sc);
            v6_px = (P.g_gw >> 1) - (v4_pw >> 1);
            v7_py = (P.g_gh >> 1) - (v5_ph >> 1);
            B.Statement = 2945;
            P.F_panel(v6_px, v7_py, v4_pw, v5_ph);
            B.Statement = 2946;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontbig);
            B.Statement = 2947;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v7_py + 18f * v0_sc), "Settings", 255, 200, 90, 1);
            P.g_menucount = 5;
            B.Statement = 2949;
            v1_sel = P.F_menunav(v1_sel, P.g_menucount);
            v8_act = P.g_menuact;
            if (!(((v8_act == 3 ? 1 : 0) | (v8_act == 4 ? 1 : 0)) != 0)) goto L2;
            v9_d = 1;
            if (!(v8_act == 3)) goto L3;
            v9_d = -1;
            L3: ;
            switch (v1_sel)
            {
                case 0: goto L4;
                case 1: goto L5;
                case 2: goto L6;
            }
            goto L7;
            L4: ;
            B.Statement = 2956;
            P.g_musicvol = P.F_clampf((float)global::Bolt.Blitz.BlitzConvert.ToInt((P.g_musicvol + (float)v9_d * 0.1f) * 10f + 0.5f) / 10f, 0f, 1f);
            if (!(P.g_chmusic != 0)) goto L8;
            B.Statement = 2958;
            global::Bolt.Blitz.AudioCommands.ChannelVolume(B.Runtime, P.g_chmusic, P.g_musicvol * 0.6f);
            L8: ;
            goto L7;
            L5: ;
            B.Statement = 2959;
            P.g_sfxvol = P.F_clampf((float)global::Bolt.Blitz.BlitzConvert.ToInt((P.g_sfxvol + (float)v9_d * 0.1f) * 10f + 0.5f) / 10f, 0f, 1f);
            B.Statement = 2960;
            P.F_playsfx(P.g_sndclick, 1f);
            goto L7;
            L6: ;
            B.Statement = 2961;
            P.g_winsize = P.F_clampi(P.g_winsize + v9_d, 0, 3);
            goto L7;
            L7: ;
            L2: ;
            v10_rh = global::Bolt.Blitz.BlitzConvert.ToInt(62f * v0_sc);
            v11_y = global::Bolt.Blitz.BlitzConvert.ToInt((float)v7_py + 100f * v0_sc);
            v12_i = 0;
            goto L9;
            L10: ;
            v13_ry = v11_y + v12_i * v10_rh;
            if (!(v12_i == v1_sel)) goto L11;
            B.Statement = 2967;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 170, 60);
            B.Statement = 2968;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_px + 24f * v0_sc), v13_ry, global::Bolt.Blitz.BlitzConvert.ToInt((float)v4_pw - 48f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_rh - 8f * v0_sc), 1);
            B.Statement = 2969;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 40, 24, 8);
            goto L12;
            L11: ;
            B.Statement = 2970;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 220, 226, 236);
            L12: ;
            B.Statement = 2971;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmenu);
            v14_lab = "";
            v15_val = "";
            switch (v12_i)
            {
                case 0: goto L13;
                case 1: goto L14;
                case 2: goto L15;
                case 3: goto L16;
                case 4: goto L17;
            }
            goto L18;
            L13: ;
            v14_lab = "Music volume";
            B.Statement = 2976;
            v15_val = "<  " + P.F_voltext(P.g_musicvol) + "  >";
            goto L18;
            L14: ;
            v14_lab = "Sound volume";
            B.Statement = 2978;
            v15_val = "<  " + P.F_voltext(P.g_sfxvol) + "  >";
            goto L18;
            L15: ;
            v14_lab = "Window size";
            B.Statement = 2980;
            v15_val = "<  " + global::Bolt.Blitz.BlitzConvert.ToString(B.At(P.F_winw(P.g_winsize), 2980)) + " x " + global::Bolt.Blitz.BlitzConvert.ToString(P.F_winh(P.g_winsize)) + "  >";
            goto L18;
            L16: ;
            v14_lab = "Reset progress";
            goto L18;
            L17: ;
            v14_lab = "Back";
            goto L18;
            L18: ;
            if (!(v12_i >= 3)) goto L19;
            B.Statement = 2984;
            t17 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v13_ry + 8f * v0_sc);
            t18 = v14_lab;
            t19 = (P.g_gw >> 1) - (global::Bolt.Blitz.TextCommands.StringWidth(B.Runtime, v14_lab) >> 1);
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, t19, t17, t18, 0, 0);
            goto L20;
            L19: ;
            B.Statement = 2985;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_px + 44f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v13_ry + 8f * v0_sc), v14_lab, 0, 0);
            B.Statement = 2986;
            t20 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v13_ry + 8f * v0_sc);
            t21 = v15_val;
            t22 = global::Bolt.Blitz.BlitzConvert.ToInt((float)(v6_px + v4_pw) - 44f * v0_sc - (float)global::Bolt.Blitz.TextCommands.StringWidth(B.Runtime, v15_val));
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, t22, t20, t21, 0, 0);
            L20: ;
            v12_i = v12_i + 1;
            L9: ;
            if (!(v12_i > 4)) goto L10;
            B.Statement = 2988;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            if (!(P.g_winsize != v3_startwin)) goto L21;
            v2_note = "The new window size applies the next time you start the game.";
            L21: ;
            if (!(v2_note != "")) goto L22;
            B.Statement = 2992;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)(v7_py + v5_ph) - 70f * v0_sc), v2_note, 255, 235, 170, 1);
            L22: ;
            B.Statement = 2993;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fonttiny);
            B.Statement = 2994;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)(v7_py + v5_ph) - 34f * v0_sc), "Up/Down choose   Left/Right change   Esc back", 190, 200, 220, 1);
            B.Statement = 2995;
            if (!(P.F_autostep("07-settings") != 0)) goto L23;
            goto L24;
            L23: ;
            B.Statement = 2997;
            P.F_endframe();
            if (!(P.g_menuact == 2)) goto L25;
            B.Statement = 2999;
            P.F_playsfx(P.g_sndback, 1f);
            goto L24;
            L25: ;
            if (!(P.g_menuact == 1)) goto L26;
            if (!(v1_sel == 4)) goto L27;
            B.Statement = 3003;
            P.F_playsfx(P.g_sndback, 1f);
            goto L24;
            L27: ;
            if (!(v1_sel == 3)) goto L28;
            B.Statement = 3006;
            if (!(P.F_confirm("Reset all progress?") != 0)) goto L29;
            B.Statement = 3007;
            P.F_resetprogress();
            v2_note = "Progress reset.";
            L29: ;
            B.Statement = 3009;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            L28: ;
            L26: ;
            goto L1;
            L24: ;
            B.Statement = 3010;
            P.F_savesettings();
            return t23;
        }
    }

    public static int F_addcred(string v0_t)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            if (!(P.g_credcount > 250)) goto L0;
            t1 = default(int);
            goto L1;
            L0: ;
            B.Statement = 3013;
            P.a_credline[P.g_credcount] = v0_t;
            P.g_credcount = P.g_credcount + 1;
            L1: ;
            return t1;
        }
    }

    public static int F_readcredits()
    {
        unchecked
        {
            int v0_f = default;
            int t1 = default;
            v0_f = default(int);
            t1 = default(int);
            P.g_credcount = 0;
            B.Statement = 3016;
            P.F_addcred("GAME");
            B.Statement = 3017;
            P.F_addcred("Cargo Hill - a game by Sviatoslav Kolesnyk");
            B.Statement = 3018;
            P.F_addcred("");
            B.Statement = 3019;
            P.F_addcred("ENGINE");
            B.Statement = 3020;
            P.F_addcred("Bolt, a Blitz3D-compatible engine on .NET");
            B.Statement = 3021;
            P.F_addcred("Programmed in Blitz BASIC");
            B.Statement = 3022;
            P.F_addcred("");
            B.Statement = 3023;
            if (!(global::Bolt.Blitz.FileCommands.FileType(B.Runtime, "credits.txt") == 1)) goto L0;
            B.Statement = 3024;
            v0_f = global::Bolt.Blitz.FileCommands.ReadFile(B.Runtime, "credits.txt");
            if (!(v0_f != 0)) goto L1;
            L2: ;
            B.Statement = 3027;
            if (!(global::Bolt.Blitz.StreamCommands.Eof(B.Runtime, v0_f) != 0)) goto L3;
            goto L4;
            L3: ;
            B.Statement = 3029;
            P.F_addcred(global::Bolt.Blitz.StringCommands.Trim(global::Bolt.Blitz.StreamCommands.ReadLine(B.Runtime, v0_f)));
            goto L2;
            L4: ;
            B.Statement = 3030;
            global::Bolt.Blitz.FileCommands.CloseFile(B.Runtime, v0_f);
            L1: ;
            L0: ;
            B.Statement = 3031;
            P.F_addcred("");
            B.Statement = 3032;
            P.F_addcred("Thank you for playing!");
            return t1;
        }
    }

    public static int F_iscredheader(string v0_t)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            B.Statement = 3033;
            if (!(global::Bolt.Blitz.StringCommands.Len(v0_t) == 0)) goto L0;
            t1 = 0;
            goto L1;
            L0: ;
            B.Statement = 3035;
            t1 = v0_t == global::Bolt.Blitz.StringCommands.Upper(v0_t) ? 1 : 0;
            goto L1;
            L1: ;
            return t1;
        }
    }

    public static int F_creditsscreen()
    {
        unchecked
        {
            float v0_sc = default;
            float v1_scroll = default;
            int v2_pw = default;
            int v3_px = default;
            int v4_py = default;
            int v5_ph = default;
            int v6_vy = default;
            int v7_vh = default;
            float t8 = default;
            int v9_lh = default;
            float v10_y = default;
            int v11_i = default;
            int t12 = default;
            string t13 = default;
            int t14 = default;
            int t15 = default;
            string t16 = default;
            int t17 = default;
            float v18_total = default;
            int t19 = default;
            v0_sc = default(float);
            v1_scroll = default(float);
            v2_pw = default(int);
            v3_px = default(int);
            v4_py = default(int);
            v5_ph = default(int);
            v6_vy = default(int);
            v7_vh = default(int);
            v9_lh = default(int);
            v10_y = default(float);
            v11_i = default(int);
            v18_total = default(float);
            t19 = default(int);
            B.Statement = 3036;
            P.F_playtune("country/menu.mp3");
            B.Statement = 3037;
            v0_sc = P.F_uiscale();
            v1_scroll = 0f;
            B.Statement = 3039;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            P.g_scrframes = 0;
            L0: ;
            B.Statement = 3042;
            P.F_drawback();
            v2_pw = global::Bolt.Blitz.BlitzConvert.ToInt(780f * v0_sc);
            v3_px = (P.g_gw >> 1) - (v2_pw >> 1);
            v4_py = global::Bolt.Blitz.BlitzConvert.ToInt(24f * v0_sc);
            v5_ph = global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh - 48f * v0_sc);
            B.Statement = 3047;
            P.F_panel(v3_px, v4_py, v2_pw, v5_ph);
            B.Statement = 3048;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontbig);
            B.Statement = 3049;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v4_py + 14f * v0_sc), "Credits", 255, 200, 90, 1);
            v6_vy = global::Bolt.Blitz.BlitzConvert.ToInt((float)v4_py + 84f * v0_sc);
            v7_vh = global::Bolt.Blitz.BlitzConvert.ToInt((float)v5_ph - 130f * v0_sc);
            B.Statement = 3052;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            B.Statement = 3053;
            v9_lh = global::Bolt.Blitz.BlitzConvert.ToInt(P.Seq(t8 = 10f * v0_sc, (float)global::Bolt.Blitz.TextCommands.FontHeight(B.Runtime) + t8));
            B.Statement = 3054;
            global::Bolt.Blitz.DrawCommands.Viewport(B.Runtime, v3_px + 4, v6_vy, v2_pw - 8, v7_vh);
            v10_y = (float)(v6_vy + 10) - v1_scroll;
            v11_i = 0;
            goto L1;
            L2: ;
            B.Statement = 3057;
            if (!(P.F_iscredheader(P.a_credline[v11_i]) != 0)) goto L3;
            B.Statement = 3058;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 190, 80);
            B.Statement = 3059;
            t12 = global::Bolt.Blitz.BlitzConvert.ToInt(v10_y + 8f * v0_sc);
            t13 = P.a_credline[v11_i];
            t14 = (P.g_gw >> 1) - (global::Bolt.Blitz.TextCommands.StringWidth(B.Runtime, P.a_credline[v11_i]) >> 1);
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, t14, t12, t13, 0, 0);
            goto L4;
            L3: ;
            B.Statement = 3060;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 225, 232, 245);
            B.Statement = 3061;
            t15 = (P.g_gw >> 1) - (global::Bolt.Blitz.TextCommands.StringWidth(B.Runtime, P.a_credline[v11_i]) >> 1);
            t16 = P.a_credline[v11_i];
            t17 = global::Bolt.Blitz.BlitzConvert.ToInt(v10_y);
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, t15, t17, t16, 0, 0);
            L4: ;
            v10_y = v10_y + (float)v9_lh;
            v11_i = v11_i + 1;
            L1: ;
            if (!(v11_i > P.g_credcount - 1)) goto L2;
            B.Statement = 3064;
            global::Bolt.Blitz.DrawCommands.Viewport(B.Runtime, 0, 0, P.g_gw, P.g_gh);
            v18_total = (float)(P.g_credcount * v9_lh);
            v1_scroll = v1_scroll + 0.7f;
            B.Statement = 3067;
            if (!((global::Bolt.Blitz.InputCommands.KeyDown(B.Runtime, 208) | global::Bolt.Blitz.InputCommands.KeyDown(B.Runtime, 31)) != 0)) goto L5;
            v1_scroll = v1_scroll + 4f;
            L5: ;
            B.Statement = 3069;
            if (!((global::Bolt.Blitz.InputCommands.KeyDown(B.Runtime, 200) | global::Bolt.Blitz.InputCommands.KeyDown(B.Runtime, 17)) != 0)) goto L6;
            v1_scroll = v1_scroll - 4f;
            L6: ;
            if (!(v1_scroll < 0f)) goto L7;
            v1_scroll = 0f;
            L7: ;
            if (!!(v1_scroll <= v18_total)) goto L8;
            v1_scroll = 0f;
            L8: ;
            B.Statement = 3075;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fonttiny);
            B.Statement = 3076;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)(v4_py + v5_ph) - 30f * v0_sc), "Up/Down scroll   Esc back", 190, 200, 220, 1);
            B.Statement = 3077;
            if (!(P.F_autostep("08-credits") != 0)) goto L9;
            goto L10;
            L9: ;
            B.Statement = 3079;
            P.F_endframe();
            B.Statement = 3080;
            if (!(P.F_anykey() != 0)) goto L11;
            B.Statement = 3081;
            P.F_playsfx(P.g_sndback, 1f);
            goto L10;
            L11: ;
            goto L0;
            L10: ;
            return t19;
        }
    }

    public static int F_rowdraw(int v0_cx, int v1_y, int v2_sel)
    {
        unchecked
        {
            int v3_gap = default;
            int v4_total = default;
            int v5_i = default;
            int t6 = default;
            int v7_x = default;
            int v8_w = default;
            int t9 = default;
            int t10 = default;
            int t11 = default;
            int t12 = default;
            int t13 = default;
            int t14 = default;
            int t15 = default;
            int t16 = default;
            int t17 = default;
            int t18 = default;
            int t19 = default;
            int t20 = default;
            string t21 = default;
            int t22 = default;
            int t23 = default;
            int t24 = default;
            v3_gap = default(int);
            v4_total = default(int);
            v5_i = default(int);
            v7_x = default(int);
            v8_w = default(int);
            t24 = default(int);
            B.Statement = 3083;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmenu);
            B.Statement = 3084;
            v3_gap = global::Bolt.Blitz.BlitzConvert.ToInt(14f * P.F_uiscale());
            v4_total = 0;
            v5_i = 0;
            goto L0;
            L1: ;
            B.Statement = 3087;
            v4_total = P.Seq(t6 = global::Bolt.Blitz.TextCommands.StringWidth(B.Runtime, P.a_menuitem[v5_i]), v4_total + t6) + 40 + v3_gap;
            v5_i = v5_i + 1;
            L0: ;
            if (!(v5_i > P.g_menucount - 1)) goto L1;
            v7_x = v0_cx - (v4_total - v3_gap >> 1);
            v5_i = 0;
            goto L2;
            L3: ;
            B.Statement = 3091;
            v8_w = global::Bolt.Blitz.TextCommands.StringWidth(B.Runtime, P.a_menuitem[v5_i]) + 40;
            if (!(v5_i == v2_sel)) goto L4;
            B.Statement = 3093;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 170, 60);
            B.Statement = 3094;
            t9 = global::Bolt.Blitz.TextCommands.FontHeight(B.Runtime) + 14;
            t10 = v8_w;
            t11 = v1_y;
            t12 = v7_x;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, t12, t11, t10, t9, 1);
            B.Statement = 3095;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 40, 24, 8);
            goto L5;
            L4: ;
            B.Statement = 3096;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 44, 56, 78);
            B.Statement = 3097;
            t13 = global::Bolt.Blitz.TextCommands.FontHeight(B.Runtime) + 14;
            t14 = v8_w;
            t15 = v1_y;
            t16 = v7_x;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, t16, t15, t14, t13, 1);
            B.Statement = 3098;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 80, 90, 110);
            B.Statement = 3099;
            t17 = global::Bolt.Blitz.TextCommands.FontHeight(B.Runtime) + 14;
            t18 = v8_w;
            t19 = v1_y;
            t20 = v7_x;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, t20, t19, t18, t17, 0);
            B.Statement = 3100;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 220, 226, 236);
            L5: ;
            B.Statement = 3101;
            t21 = P.a_menuitem[v5_i];
            t22 = v1_y + 7;
            t23 = v7_x + 20;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, t23, t22, t21, 0, 0);
            v7_x = v7_x + v8_w + v3_gap;
            v5_i = v5_i + 1;
            L2: ;
            if (!(v5_i > P.g_menucount - 1)) goto L3;
            return t24;
        }
    }

    public static int F_rownav(int v0_sel)
    {
        unchecked
        {
            int t1 = default;
            t1 = default(int);
            B.Statement = 3104;
            v0_sel = P.F_menunav(v0_sel, P.g_menucount);
            if (!(P.g_menuact == 3)) goto L0;
            B.Statement = 3106;
            v0_sel = B.Modulo(v0_sel + P.g_menucount - 1, P.g_menucount);
            P.g_menuact = 0;
            B.Statement = 3108;
            P.F_playsfx(P.g_sndmove, 0.6f);
            L0: ;
            if (!(P.g_menuact == 4)) goto L1;
            B.Statement = 3110;
            v0_sel = B.Modulo(v0_sel + 1, P.g_menucount);
            P.g_menuact = 0;
            B.Statement = 3112;
            P.F_playsfx(P.g_sndmove, 0.6f);
            L1: ;
            t1 = v0_sel;
            goto L2;
            L2: ;
            return t1;
        }
    }

    public static int F_pausemenu()
    {
        unchecked
        {
            float v0_sc = default;
            int v1_sel = default;
            int v2_pw = default;
            int v3_ph = default;
            int v4_px = default;
            int v5_py = default;
            int t6 = default;
            string t7 = default;
            v0_sc = default(float);
            v1_sel = default(int);
            v2_pw = default(int);
            v3_ph = default(int);
            v4_px = default(int);
            v5_py = default(int);
            t6 = default(int);
            if (!B.HasStack())
            {
                throw B.StackOverflow();
            }
            B.Statement = 3114;
            v0_sc = P.F_uiscale();
            v1_sel = 0;
            B.Statement = 3116;
            P.F_stopengine();
            B.Statement = 3117;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            P.g_scrframes = 0;
            L0: ;
            B.Statement = 3120;
            P.F_drawback();
            v2_pw = global::Bolt.Blitz.BlitzConvert.ToInt(440f * v0_sc);
            v3_ph = global::Bolt.Blitz.BlitzConvert.ToInt(340f * v0_sc);
            v4_px = (P.g_gw >> 1) - (v2_pw >> 1);
            v5_py = (P.g_gh >> 1) - (v3_ph >> 1);
            B.Statement = 3125;
            P.F_panel(v4_px, v5_py, v2_pw, v3_ph);
            B.Statement = 3126;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontbig);
            B.Statement = 3127;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v5_py + 18f * v0_sc), "Paused", 255, 200, 90, 1);
            P.g_menucount = 4;
            B.Statement = 3129;
            P.a_menuitem[0] = "Resume";
            B.Statement = 3130;
            P.a_menuitem[1] = "Restart";
            B.Statement = 3131;
            P.a_menuitem[2] = "Settings";
            B.Statement = 3132;
            P.a_menuitem[3] = "Quit to menu";
            B.Statement = 3133;
            v1_sel = P.F_menunav(v1_sel, P.g_menucount);
            B.Statement = 3134;
            P.F_menudraw(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v5_py + 100f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v2_pw - 60f * v0_sc), v1_sel);
            B.Statement = 3135;
            if (!(P.F_autostep("12-pause") != 0)) goto L1;
            t6 = 1;
            goto L2;
            L1: ;
            B.Statement = 3137;
            P.F_endframe();
            if (!(P.g_menuact == 2)) goto L3;
            B.Statement = 3139;
            P.F_playsfx(P.g_sndback, 1f);
            t6 = 1;
            goto L2;
            L3: ;
            if (!(P.g_menuact == 1)) goto L4;
            B.Statement = 3142;
            P.F_playsfx(P.g_sndclick, 1f);
            switch (v1_sel)
            {
                case 0: goto L5;
                case 1: goto L6;
                case 2: goto L7;
                case 3: goto L8;
            }
            goto L9;
            L5: ;
            t6 = 1;
            goto L2;
            goto L9;
            L6: ;
            t6 = 2;
            goto L2;
            goto L9;
            L7: ;
            B.Statement = 3146;
            P.F_settingsscreen();
            B.Statement = 3147;
            P.F_playtune(B.At(P.F_leveltune(P.g_lvlnum), 3147));
            B.Statement = 3148;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            goto L9;
            L8: ;
            B.Statement = 3149;
            if (!(P.F_confirm("Quit to the menu?") != 0)) goto L10;
            t6 = 3;
            goto L2;
            L10: ;
            B.Statement = 3151;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            goto L9;
            L9: ;
            L4: ;
            goto L0;
            L2: ;
            B.KeepFrame();
            return t6;
        }
    }

    public static int F_drawintro(int v0_n, float v1_a)
    {
        unchecked
        {
            float v2_sc = default;
            int v3_pw = default;
            int v4_ph = default;
            int v5_px = default;
            int v6_py = default;
            int v7_cnt = default;
            T_cargo v8_c = default;
            T_cargo t9 = default;
            int v10_x = default;
            int t11 = default;
            int t12 = default;
            int t13 = default;
            T_cargo t14 = default;
            int t15 = default;
            v2_sc = default(float);
            v3_pw = default(int);
            v4_ph = default(int);
            v5_px = default(int);
            v6_py = default(int);
            v7_cnt = default(int);
            v8_c = default(T_cargo);
            v10_x = default(int);
            t15 = default(int);
            B.Statement = 3152;
            v2_sc = P.F_uiscale();
            v3_pw = global::Bolt.Blitz.BlitzConvert.ToInt(620f * v2_sc);
            v4_ph = global::Bolt.Blitz.BlitzConvert.ToInt(230f * v2_sc);
            v5_px = (P.g_gw >> 1) - (v3_pw >> 1);
            v6_py = global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.2f);
            B.Statement = 3157;
            P.F_panel(v5_px, v6_py, v3_pw, v4_ph);
            B.Statement = 3158;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmenu);
            B.Statement = 3159;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_py + 14f * v2_sc), "Level " + global::Bolt.Blitz.BlitzConvert.ToString(v0_n), 255, 200, 90, 1);
            B.Statement = 3160;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontbig);
            B.Statement = 3161;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_py + 58f * v2_sc), P.g_lvlname, 255, 255, 255, 1);
            B.Statement = 3162;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            B.Statement = 3163;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_py + 130f * v2_sc), "Deliver", 200, 215, 240, 1);
            v7_cnt = 0;
            B.Statement = 3165;
            t9 = B.First<T_cargo>(P.l_cargo);
            v8_c = t9;
            if ((object)t9 == null) goto L0;
            L1: ;
            v7_cnt = v7_cnt + 1;
            B.Statement = 3167;
            t9 = B.EachNext<T_cargo>(v8_c);
            v8_c = t9;
            if ((object)t9 != null) goto L1;
            L0: ;
            v10_x = global::Bolt.Blitz.BlitzConvert.ToInt((float)(P.g_gw >> 1) - (float)(v7_cnt * 22) * v2_sc + 22f * v2_sc);
            B.Statement = 3169;
            t14 = B.First<T_cargo>(P.l_cargo);
            v8_c = t14;
            if ((object)t14 == null) goto L2;
            L3: ;
            B.Statement = 3170;
            t11 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_py + 184f * v2_sc);
            t12 = v10_x;
            t13 = B.Live<T_cargo>(v8_c).f_img;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, t13, t12, t11, 0);
            v10_x = global::Bolt.Blitz.BlitzConvert.ToInt((float)v10_x + 44f * v2_sc);
            B.Statement = 3172;
            t14 = B.EachNext<T_cargo>(v8_c);
            v8_c = t14;
            if ((object)t14 != null) goto L3;
            L2: ;
            return t15;
        }
    }

    public static int F_playonce(int v0_n)
    {
        unchecked
        {
            string t1 = default;
            int v2_fr = default;
            int v3_r = default;
            int v4_i = default;
            int t5 = default;
            int v6_firstfinish = default;
            v2_fr = default(int);
            v3_r = default(int);
            v4_i = default(int);
            t5 = default(int);
            v6_firstfinish = default(int);
            P.g_backon = 0;
            B.Statement = 3174;
            P.F_startlevel(v0_n);
            P.g_ingame = 1;
            B.Statement = 3176;
            P.F_playtune(B.At(P.F_leveltune(v0_n), 3176));
            B.Statement = 3177;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            v2_fr = 0;
            v3_r = 0;
            v4_i = 1;
            goto L0;
            L1: ;
            B.Statement = 3181;
            P.F_playstep(0);
            B.Statement = 3182;
            P.F_updatecamera(v4_i == 1 ? 1 : 0);
            v2_fr = v2_fr + 1;
            B.Statement = 3184;
            P.F_drawlevel(v2_fr);
            B.Statement = 3185;
            P.F_drawhud();
            B.Statement = 3186;
            P.F_drawintro(v0_n, 1f);
            B.Statement = 3187;
            P.F_endframe();
            B.Statement = 3188;
            if (!((global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 28) | global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 57)) != 0)) goto L2;
            goto L3;
            L2: ;
            v4_i = v4_i + 1;
            L0: ;
            if (!(v4_i > 100)) goto L1;
            L3: ;
            B.Statement = 3191;
            P.F_stopengine();
            L4: ;
            B.Statement = 3193;
            if (!(global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 19) != 0)) goto L5;
            B.Statement = 3194;
            P.F_stopengine();
            P.g_ingame = 0;
            t5 = 2;
            goto L6;
            L5: ;
            B.Statement = 3197;
            if (!((global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 1) | global::Bolt.Blitz.InputCommands.KeyHit(B.Runtime, 25)) != 0)) goto L7;
            B.Statement = 3198;
            v3_r = P.F_pausemenu();
            B.Statement = 3199;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            if (!(v3_r == 2)) goto L8;
            B.Statement = 3201;
            P.F_stopengine();
            P.g_ingame = 0;
            t5 = 2;
            goto L6;
            L8: ;
            if (!(v3_r == 3)) goto L9;
            B.Statement = 3205;
            P.F_stopengine();
            P.g_ingame = 0;
            t5 = 3;
            goto L6;
            L9: ;
            L7: ;
            B.Statement = 3208;
            P.F_playstep(1);
            B.Statement = 3209;
            P.F_updatecamera(0);
            v2_fr = v2_fr + 1;
            B.Statement = 3211;
            P.F_drawlevel(v2_fr);
            B.Statement = 3212;
            P.F_drawhud();
            B.Statement = 3213;
            P.F_endframe();
            if (!(P.g_playresult != 0)) goto L4;
            if (!(P.g_playresult == 2)) goto L10;
            v4_i = 1;
            goto L11;
            L12: ;
            B.Statement = 3217;
            P.F_playstep(0);
            B.Statement = 3218;
            P.F_updatecamera(0);
            v2_fr = v2_fr + 1;
            B.Statement = 3220;
            P.F_drawlevel(v2_fr);
            B.Statement = 3221;
            P.F_drawhud();
            B.Statement = 3222;
            P.F_endframe();
            v4_i = v4_i + 1;
            L11: ;
            if (!(v4_i > 50)) goto L12;
            L10: ;
            B.Statement = 3224;
            P.F_stopengine();
            if (!(P.g_playresult == 1)) goto L13;
            v6_firstfinish = (v0_n == 8 ? 1 : 0) & (P.g_gamefinished == 0 ? 1 : 0);
            B.Statement = 3227;
            P.F_finishdelivered(v0_n);
            B.Statement = 3228;
            v3_r = P.F_levelcompletescreen(v0_n, v6_firstfinish);
            if (!(v6_firstfinish != 0)) goto L14;
            P.g_ingame = 0;
            B.Statement = 3231;
            P.F_endingscreen();
            B.Statement = 3232;
            P.F_creditsscreen();
            v3_r = 3;
            L14: ;
            goto L15;
            L13: ;
            B.Statement = 3234;
            v3_r = P.F_levelfailedscreen(v0_n);
            L15: ;
            P.g_ingame = 0;
            P.g_backon = 0;
            t5 = v3_r;
            goto L6;
            L6: ;
            return t5;
        }
    }

    public static int F_playfrom(int v0_n)
    {
        unchecked
        {
            int v1_r = default;
            int t2 = default;
            v1_r = default(int);
            t2 = default(int);
            L0: ;
            B.Statement = 3240;
            v1_r = P.F_playonce(v0_n);
            if (!(v1_r == 3)) goto L1;
            goto L2;
            L1: ;
            if (!(v1_r == 1)) goto L3;
            if (!(v0_n >= 8)) goto L4;
            goto L2;
            L4: ;
            v0_n = v0_n + 1;
            L3: ;
            goto L0;
            L2: ;
            B.Statement = 3247;
            P.F_playtune("country/menu.mp3");
            return t2;
        }
    }

    public static int F_finishdelivered(int v0_n)
    {
        unchecked
        {
            int t1 = default;
            int t2 = default;
            int t3 = default;
            int t4 = default;
            int t5 = default;
            t5 = default(int);
            P.g_restime = (float)P.g_levelframes / 60f;
            B.Statement = 3249;
            P.g_resmedal = P.F_medalfor(P.g_restime, P.g_cargokept, P.g_cargototal);
            B.Statement = 3250;
            P.g_rescoins = P.F_earncoins(v0_n, P.g_resmedal);
            P.g_coins = P.g_coins + P.g_rescoins;
            P.g_totalcoinsearned = P.g_totalcoinsearned + P.g_rescoins;
            B.Statement = 3253;
            P.g_resnewbest = P.Seq(t2 = B.FloatEqual(P.a_besttime[v0_n], 0f) ? 1 : 0, P.Seq(t1 = P.a_bestmedal[v0_n], P.g_resmedal > t1 ? 1 : 0) | t2) | (P.g_restime < P.a_besttime[v0_n] ? 1 : 0);
            B.Statement = 3254;
            if (!P.Seq(t3 = P.a_bestmedal[v0_n], P.g_resmedal > t3)) goto L0;
            B.Statement = 3255;
            P.a_bestmedal[v0_n] = P.g_resmedal;
            L0: ;
            B.Statement = 3256;
            if (!(((B.FloatEqual(P.a_besttime[v0_n], 0f) ? 1 : 0) | (P.g_restime < P.a_besttime[v0_n] ? 1 : 0)) != 0)) goto L1;
            B.Statement = 3257;
            P.a_besttime[v0_n] = P.g_restime;
            L1: ;
            B.Statement = 3258;
            if (!P.Seq(t4 = P.a_bestcargo[v0_n], P.g_cargokept > t4)) goto L2;
            B.Statement = 3259;
            P.a_bestcargo[v0_n] = P.g_cargokept;
            L2: ;
            if (!(((v0_n < 8 ? 1 : 0) & (P.g_unlocked < v0_n + 1 ? 1 : 0)) != 0)) goto L3;
            P.g_unlocked = v0_n + 1;
            L3: ;
            if (!(v0_n == 8)) goto L4;
            P.g_gamefinished = 1;
            L4: ;
            B.Statement = 3264;
            P.F_saveprogress();
            return t5;
        }
    }

    public static int F_levelcompletescreen(int v0_n, int v1_finallvl)
    {
        unchecked
        {
            float v2_sc = default;
            int v3_sel = default;
            int v4_pw = default;
            int v5_ph = default;
            int v6_px = default;
            int v7_py = default;
            string t8 = default;
            int t9 = default;
            int t10 = default;
            string t11 = default;
            int v12_tx = default;
            string t13 = default;
            int t14 = default;
            int t15 = default;
            string t16 = default;
            int t17 = default;
            int t18 = default;
            int t19 = default;
            string t20 = default;
            v2_sc = default(float);
            v3_sel = default(int);
            v4_pw = default(int);
            v5_ph = default(int);
            v6_px = default(int);
            v7_py = default(int);
            v12_tx = default(int);
            t19 = default(int);
            if (!B.HasStack())
            {
                throw B.StackOverflow();
            }
            B.Statement = 3265;
            P.F_playtune("country/menu.mp3");
            if (!(P.g_autotest == 0)) goto L0;
            B.Statement = 3267;
            P.F_playsfx(P.g_sndwin, 1f);
            L0: ;
            B.Statement = 3268;
            v2_sc = P.F_uiscale();
            v3_sel = 0;
            B.Statement = 3270;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            P.g_scrframes = 0;
            L1: ;
            B.Statement = 3273;
            P.F_drawback();
            v4_pw = global::Bolt.Blitz.BlitzConvert.ToInt(700f * v2_sc);
            v5_ph = global::Bolt.Blitz.BlitzConvert.ToInt(500f * v2_sc);
            v6_px = (P.g_gw >> 1) - (v4_pw >> 1);
            v7_py = (P.g_gh >> 1) - (v5_ph >> 1);
            B.Statement = 3278;
            P.F_panel(v6_px, v7_py, v4_pw, v5_ph);
            B.Statement = 3279;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontbig);
            B.Statement = 3280;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v7_py + 16f * v2_sc), "Level complete", 255, 200, 90, 1);
            B.Statement = 3281;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            B.Statement = 3282;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v7_py + 72f * v2_sc), global::Bolt.Blitz.BlitzConvert.ToString(v0_n) + ". " + P.g_lvlname, 200, 215, 240, 1);
            B.Statement = 3283;
            P.F_medaldot(global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_px + 120f * v2_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v7_py + 190f * v2_sc), global::Bolt.Blitz.BlitzConvert.ToInt(52f * v2_sc), P.g_resmedal);
            B.Statement = 3284;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmenu);
            B.Statement = 3285;
            t8 = B.At(P.F_medalname(P.g_resmedal), 3285) + " medal";
            t9 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v7_py + 252f * v2_sc);
            t10 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_px + 120f * v2_sc);
            P.F_shadowtext(t10, t9, t8, 255, 240, 200, 1);
            v12_tx = global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_px + 250f * v2_sc);
            B.Statement = 3287;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmenu);
            B.Statement = 3288;
            t13 = "Time  " + B.At(P.F_formattime(P.g_restime), 3288);
            t14 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v7_py + 110f * v2_sc);
            t15 = v12_tx;
            P.F_shadowtext(t15, t14, t13, 255, 255, 255, 0);
            B.Statement = 3289;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            B.Statement = 3290;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 200, 210, 225);
            B.Statement = 3291;
            t16 = "Gold " + B.At(P.F_formattime(P.g_lvlgoldtime), 3291) + "    Silver " + B.At(P.F_formattime(P.g_lvlsilvertime), 3291);
            t17 = global::Bolt.Blitz.BlitzConvert.ToInt((float)v7_py + 150f * v2_sc);
            t18 = v12_tx;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, t18, t17, t16, 0, 0);
            B.Statement = 3292;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmenu);
            B.Statement = 3293;
            P.F_shadowtext(v12_tx, global::Bolt.Blitz.BlitzConvert.ToInt((float)v7_py + 190f * v2_sc), "Cargo  " + global::Bolt.Blitz.BlitzConvert.ToString(P.g_cargokept) + " / " + global::Bolt.Blitz.BlitzConvert.ToString(P.g_cargototal), 255, 255, 255, 0);
            if (!(P.g_resnewbest != 0)) goto L2;
            B.Statement = 3295;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            B.Statement = 3296;
            P.F_shadowtext(v12_tx, global::Bolt.Blitz.BlitzConvert.ToInt((float)v7_py + 230f * v2_sc), "New best!", 120, 230, 130, 0);
            L2: ;
            B.Statement = 3297;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, P.g_imgcoin, global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_px + 60f * v2_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v7_py + 318f * v2_sc), 0);
            B.Statement = 3298;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            B.Statement = 3299;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 255, 220, 90);
            B.Statement = 3300;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_px + 90f * v2_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v7_py + 306f * v2_sc), "Coins earned  +" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_rescoins), 0, 0);
            B.Statement = 3301;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 210, 220, 235);
            B.Statement = 3302;
            global::Bolt.Blitz.TextCommands.Text(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_px + 90f * v2_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v7_py + 340f * v2_sc), "Cargo +" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_earncargo) + "     Picked up +" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_earnpickup) + "     Medal +" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_earnmedal), 0, 0);
            P.g_menucount = 0;
            if (!(v1_finallvl == 0)) goto L3;
            B.Statement = 3305;
            P.a_menuitem[P.g_menucount] = "Next level";
            P.g_menucount = P.g_menucount + 1;
            L3: ;
            if (!(v1_finallvl != 0)) goto L4;
            B.Statement = 3308;
            P.a_menuitem[P.g_menucount] = "Continue";
            P.g_menucount = P.g_menucount + 1;
            L4: ;
            if (!(v1_finallvl == 0)) goto L5;
            B.Statement = 3311;
            P.a_menuitem[P.g_menucount] = "Retry";
            P.g_menucount = P.g_menucount + 1;
            B.Statement = 3313;
            P.a_menuitem[P.g_menucount] = "Garage";
            P.g_menucount = P.g_menucount + 1;
            B.Statement = 3315;
            P.a_menuitem[P.g_menucount] = "Menu";
            P.g_menucount = P.g_menucount + 1;
            L5: ;
            B.Statement = 3317;
            v3_sel = P.F_rownav(v3_sel);
            B.Statement = 3318;
            P.F_rowdraw(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)(v7_py + v5_ph) - 80f * v2_sc), v3_sel);
            B.Statement = 3319;
            if (!(P.F_autostep("11-complete" + global::Bolt.Blitz.BlitzConvert.ToString(v0_n)) != 0)) goto L6;
            t19 = 1;
            goto L7;
            L6: ;
            B.Statement = 3321;
            P.F_endframe();
            if (!(P.g_menuact == 2)) goto L8;
            B.Statement = 3323;
            P.F_playsfx(P.g_sndback, 1f);
            t19 = 3;
            goto L7;
            L8: ;
            if (!(P.g_menuact == 1)) goto L9;
            B.Statement = 3326;
            P.F_playsfx(P.g_sndclick, 1f);
            if (!(v1_finallvl != 0)) goto L10;
            t19 = 1;
            goto L7;
            L10: ;
            B.Statement = 3329;
            t20 = P.a_menuitem[v3_sel];
            if (t20 == "Next level") goto L11;
            if (t20 == "Retry") goto L12;
            if (t20 == "Garage") goto L13;
            if (t20 == "Menu") goto L14;
            goto L15;
            L11: ;
            t19 = 1;
            goto L7;
            goto L15;
            L12: ;
            t19 = 2;
            goto L7;
            goto L15;
            L13: ;
            B.Statement = 3332;
            P.F_garagescreen();
            B.Statement = 3333;
            P.F_playtune("country/menu.mp3");
            B.Statement = 3334;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            goto L15;
            L14: ;
            t19 = 3;
            goto L7;
            goto L15;
            L15: ;
            L9: ;
            goto L1;
            L7: ;
            B.KeepFrame();
            return t19;
        }
    }

    public static int F_levelfailedscreen(int v0_n)
    {
        unchecked
        {
            float v1_sc = default;
            int v2_sel = default;
            int v3_pw = default;
            int v4_ph = default;
            int v5_px = default;
            int v6_py = default;
            int t7 = default;
            v1_sc = default(float);
            v2_sel = default(int);
            v3_pw = default(int);
            v4_ph = default(int);
            v5_px = default(int);
            v6_py = default(int);
            t7 = default(int);
            if (!B.HasStack())
            {
                throw B.StackOverflow();
            }
            B.Statement = 3336;
            P.F_playtune("country/menu.mp3");
            B.Statement = 3337;
            v1_sc = P.F_uiscale();
            v2_sel = 0;
            B.Statement = 3339;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            P.g_scrframes = 0;
            L0: ;
            B.Statement = 3342;
            P.F_drawback();
            v3_pw = global::Bolt.Blitz.BlitzConvert.ToInt(700f * v1_sc);
            v4_ph = global::Bolt.Blitz.BlitzConvert.ToInt(360f * v1_sc);
            v5_px = (P.g_gw >> 1) - (v3_pw >> 1);
            v6_py = (P.g_gh >> 1) - (v4_ph >> 1);
            B.Statement = 3347;
            P.F_panel(v5_px, v6_py, v3_pw, v4_ph);
            B.Statement = 3348;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontbig);
            B.Statement = 3349;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_py + 18f * v1_sc), "Level failed", 240, 100, 90, 1);
            B.Statement = 3350;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            B.Statement = 3351;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_py + 80f * v1_sc), global::Bolt.Blitz.BlitzConvert.ToString(v0_n) + ". " + P.g_lvlname, 200, 215, 240, 1);
            B.Statement = 3352;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmenu);
            B.Statement = 3353;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_py + 135f * v1_sc), P.g_failreason, 255, 240, 200, 1);
            B.Statement = 3354;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            B.Statement = 3355;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_py + 190f * v1_sc), "Cargo kept  " + global::Bolt.Blitz.BlitzConvert.ToString(P.g_cargokept) + " / " + global::Bolt.Blitz.BlitzConvert.ToString(P.g_cargototal), 200, 215, 240, 1);
            P.g_menucount = 3;
            B.Statement = 3357;
            P.a_menuitem[0] = "Retry";
            B.Statement = 3358;
            P.a_menuitem[1] = "Garage";
            B.Statement = 3359;
            P.a_menuitem[2] = "Menu";
            B.Statement = 3360;
            v2_sel = P.F_rownav(v2_sel);
            B.Statement = 3361;
            P.F_rowdraw(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)(v6_py + v4_ph) - 90f * v1_sc), v2_sel);
            B.Statement = 3362;
            if (!(P.F_autostep("11-failed" + global::Bolt.Blitz.BlitzConvert.ToString(v0_n)) != 0)) goto L1;
            t7 = 3;
            goto L2;
            L1: ;
            B.Statement = 3364;
            P.F_endframe();
            if (!(P.g_menuact == 2)) goto L3;
            B.Statement = 3366;
            P.F_playsfx(P.g_sndback, 1f);
            t7 = 3;
            goto L2;
            L3: ;
            if (!(P.g_menuact == 1)) goto L4;
            B.Statement = 3369;
            P.F_playsfx(P.g_sndclick, 1f);
            switch (v2_sel)
            {
                case 0: goto L5;
                case 1: goto L6;
                case 2: goto L7;
            }
            goto L8;
            L5: ;
            t7 = 2;
            goto L2;
            goto L8;
            L6: ;
            B.Statement = 3372;
            P.F_garagescreen();
            B.Statement = 3373;
            P.F_playtune("country/menu.mp3");
            B.Statement = 3374;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            goto L8;
            L7: ;
            t7 = 3;
            goto L2;
            goto L8;
            L8: ;
            L4: ;
            goto L0;
            L2: ;
            B.KeepFrame();
            return t7;
        }
    }

    public static int F_endingscreen()
    {
        unchecked
        {
            float v0_sc = default;
            int v1_gold = default;
            int v2_silver = default;
            int v3_bronze = default;
            int v4_i = default;
            int v5_f = default;
            int v6_roady = default;
            int v7_pw = default;
            int v8_ph = default;
            int v9_ty = default;
            int v10_cx = default;
            int t11 = default;
            v0_sc = default(float);
            v1_gold = default(int);
            v2_silver = default(int);
            v3_bronze = default(int);
            v4_i = default(int);
            v5_f = default(int);
            v6_roady = default(int);
            v7_pw = default(int);
            v8_ph = default(int);
            v9_ty = default(int);
            v10_cx = default(int);
            t11 = default(int);
            B.Statement = 3376;
            P.F_playtune("childrens-march/ending.mp3");
            B.Statement = 3377;
            v0_sc = P.F_uiscale();
            v1_gold = 0;
            v2_silver = 0;
            v3_bronze = 0;
            v4_i = 1;
            goto L0;
            L1: ;
            B.Statement = 3382;
            if (!(P.a_bestmedal[v4_i] == 3)) goto L2;
            v1_gold = v1_gold + 1;
            L2: ;
            B.Statement = 3384;
            if (!(P.a_bestmedal[v4_i] == 2)) goto L3;
            v2_silver = v2_silver + 1;
            L3: ;
            B.Statement = 3386;
            if (!(P.a_bestmedal[v4_i] == 1)) goto L4;
            v3_bronze = v3_bronze + 1;
            L4: ;
            v4_i = v4_i + 1;
            L0: ;
            if (!(v4_i > 8)) goto L1;
            B.Statement = 3389;
            P.F_cartpicinit(1.6f * v0_sc);
            v5_f = 0;
            if (!(P.g_autotest != 0)) goto L5;
            v5_f = 250;
            L5: ;
            B.Statement = 3393;
            global::Bolt.Blitz.InputCommands.FlushKeys(B.Runtime);
            P.g_scrframes = 0;
            L6: ;
            B.Statement = 3396;
            P.F_drawgradient(255, 170, 100, 255, 230, 170);
            B.Statement = 3397;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, P.g_imgcloud1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v5_f * 0.4f % (float)(P.g_gw + 400) - 200f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.08f), 0);
            B.Statement = 3398;
            global::Bolt.Blitz.ImageCommands.DrawImage(B.Runtime, P.g_imgcloud2, global::Bolt.Blitz.BlitzConvert.ToInt(((float)v5_f * 0.25f + 700f) % (float)(P.g_gw + 400) - 200f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.4f), 0);
            B.Statement = 3399;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 120, 170, 100);
            B.Statement = 3400;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, -200, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.62f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gw * 0.9f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.8f), 1);
            B.Statement = 3401;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 90, 150, 80);
            B.Statement = 3402;
            global::Bolt.Blitz.DrawCommands.Oval(B.Runtime, global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gw * 0.35f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.68f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gw * 1f), global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.8f), 1);
            v6_roady = global::Bolt.Blitz.BlitzConvert.ToInt((float)P.g_gh * 0.9f);
            B.Statement = 3404;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 96, 74, 52);
            B.Statement = 3405;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 0, v6_roady, P.g_gw, P.g_gh - v6_roady, 1);
            B.Statement = 3406;
            global::Bolt.Blitz.GraphicsCommands.Color(B.Runtime, 70, 54, 38);
            B.Statement = 3407;
            global::Bolt.Blitz.DrawCommands.Rect(B.Runtime, 0, v6_roady, P.g_gw, 4, 1);
            v7_pw = global::Bolt.Blitz.BlitzConvert.ToInt(820f * v0_sc);
            v8_ph = global::Bolt.Blitz.BlitzConvert.ToInt(330f * v0_sc);
            B.Statement = 3410;
            P.F_panel((P.g_gw >> 1) - (v7_pw >> 1), global::Bolt.Blitz.BlitzConvert.ToInt(30f * v0_sc), v7_pw, v8_ph);
            B.Statement = 3411;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontbig);
            B.Statement = 3412;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt(48f * v0_sc), "Everything delivered!", 255, 200, 90, 1);
            B.Statement = 3413;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontsmall);
            B.Statement = 3414;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt(112f * v0_sc), "Thank you for driving the cart over all eight hills.", 225, 232, 245, 1);
            v9_ty = global::Bolt.Blitz.BlitzConvert.ToInt(190f * v0_sc);
            B.Statement = 3416;
            P.F_medaldot(global::Bolt.Blitz.BlitzConvert.ToInt((float)(P.g_gw >> 1) - 160f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_ty + 30f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt(28f * v0_sc), 3);
            B.Statement = 3417;
            P.F_medaldot(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_ty + 30f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt(28f * v0_sc), 2);
            B.Statement = 3418;
            P.F_medaldot(global::Bolt.Blitz.BlitzConvert.ToInt((float)(P.g_gw >> 1) + 160f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_ty + 30f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt(28f * v0_sc), 1);
            B.Statement = 3419;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fontmenu);
            B.Statement = 3420;
            P.F_shadowtext(global::Bolt.Blitz.BlitzConvert.ToInt((float)(P.g_gw >> 1) - 160f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_ty + 72f * v0_sc), "x " + global::Bolt.Blitz.BlitzConvert.ToString(v1_gold), 255, 255, 255, 1);
            B.Statement = 3421;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_ty + 72f * v0_sc), "x " + global::Bolt.Blitz.BlitzConvert.ToString(v2_silver), 255, 255, 255, 1);
            B.Statement = 3422;
            P.F_shadowtext(global::Bolt.Blitz.BlitzConvert.ToInt((float)(P.g_gw >> 1) + 160f * v0_sc), global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_ty + 72f * v0_sc), "x " + global::Bolt.Blitz.BlitzConvert.ToString(v3_bronze), 255, 255, 255, 1);
            B.Statement = 3423;
            P.F_shadowtext(P.g_gw >> 1, global::Bolt.Blitz.BlitzConvert.ToInt((float)v9_ty + 126f * v0_sc), "Coins earned:  " + global::Bolt.Blitz.BlitzConvert.ToString(P.g_totalcoinsearned), 255, 225, 100, 1);
            B.Statement = 3424;
            v10_cx = B.Modulo(v5_f * 3, P.g_gw + 700) - 350;
            B.Statement = 3425;
            P.F_cartpicdraw(v10_cx, global::Bolt.Blitz.BlitzConvert.ToInt((float)v6_roady - 64f * P.g_pics), (float)v10_cx / (24f * P.g_pics) * 57.3f, -1);
            B.Statement = 3426;
            global::Bolt.Blitz.TextCommands.SetFont(B.Runtime, P.g_fonttiny);
            B.Statement = 3427;
            P.F_shadowtext(P.g_gw >> 1, P.g_gh - 24, "Press Enter", 255, 255, 255, 1);
            B.Statement = 3428;
            if (!(P.F_autostep("13-ending") != 0)) goto L7;
            goto L8;
            L7: ;
            B.Statement = 3430;
            P.F_endframe();
            v5_f = v5_f + 1;
            B.Statement = 3432;
            if (!(P.F_anykey() != 0)) goto L9;
            goto L8;
            L9: ;
            goto L6;
            L8: ;
            B.Statement = 3434;
            P.F_cartpicfree();
            return t11;
        }
    }

    public static int F_quitgame()
    {
        unchecked
        {
            int t0 = default;
            t0 = default(int);
            B.Statement = 3435;
            P.F_stopengine();
            if (!(P.g_chmusic != 0)) goto L0;
            B.Statement = 3437;
            global::Bolt.Blitz.AudioCommands.StopChannel(B.Runtime, P.g_chmusic);
            L0: ;
            B.Statement = 3438;
            global::Bolt.Blitz.SystemCommands.End(B.Runtime);
            return t0;
        }
    }

    public static string F_word(string v0_s, int v1_n)
    {
        unchecked
        {
            int v2_i = default;
            int v3_p = default;
            string t4 = default;
            v2_i = default(int);
            v3_p = default(int);
            t4 = "";
            B.Statement = 3439;
            v0_s = global::Bolt.Blitz.StringCommands.Trim(v0_s) + " ";
            v2_i = 1;
            goto L0;
            L1: ;
            B.Statement = 3441;
            v3_p = global::Bolt.Blitz.StringCommands.Instr(v0_s, " ", 1);
            if (!(v3_p == 0)) goto L2;
            t4 = "";
            goto L3;
            L2: ;
            B.Statement = 3444;
            v0_s = global::Bolt.Blitz.StringCommands.Trim(global::Bolt.Blitz.StringCommands.Mid(v0_s, v3_p + 1, -1)) + " ";
            v2_i = v2_i + 1;
            L0: ;
            if (!(v2_i > v1_n - 1)) goto L1;
            B.Statement = 3446;
            v3_p = global::Bolt.Blitz.StringCommands.Instr(v0_s, " ", 1);
            B.Statement = 3447;
            t4 = global::Bolt.Blitz.StringCommands.Trim(global::Bolt.Blitz.StringCommands.Left(v0_s, v3_p - 1));
            goto L3;
            L3: ;
            return t4;
        }
    }

    public static int F_readcommandline()
    {
        unchecked
        {
            string v0_c = default;
            int v1_i = default;
            string v2_w = default;
            string t3 = default;
            int t4 = default;
            v0_c = "";
            v1_i = default(int);
            v2_w = "";
            t4 = default(int);
            B.Statement = 3448;
            v0_c = global::Bolt.Blitz.StringCommands.Lower(global::Bolt.Blitz.SystemCommands.CommandLine(B.Runtime));
            v1_i = 1;
            L0: ;
            B.Statement = 3451;
            v2_w = P.F_word(v0_c, v1_i);
            if (!(v2_w == "")) goto L1;
            goto L2;
            L1: ;
            t3 = v2_w;
            if (t3 == "autotest") goto L3;
            if (t3 == "quick") goto L4;
            if (t3 == "shots") goto L5;
            if (t3 == "nosave") goto L6;
            if (t3 == "trace") goto L7;
            if (t3 == "level") goto L8;
            goto L9;
            L3: ;
            P.g_autotest = 1;
            goto L9;
            L4: ;
            P.g_quicktest = 1;
            goto L9;
            L5: ;
            P.g_shotmode = 1;
            goto L9;
            L6: ;
            P.g_nosave = 1;
            goto L9;
            L7: ;
            P.g_tracemode = 1;
            goto L9;
            L8: ;
            B.Statement = 3460;
            P.g_cmdlevel = global::Bolt.Blitz.BlitzConvert.ToInt(P.F_word(v0_c, v1_i + 1));
            v1_i = v1_i + 1;
            if (!(((P.g_cmdlevel < 1 ? 1 : 0) | (P.g_cmdlevel > 8 ? 1 : 0)) != 0)) goto L10;
            P.g_cmdlevel = 0;
            L10: ;
            goto L9;
            L9: ;
            v1_i = v1_i + 1;
            goto L0;
            L2: ;
            if (!(P.g_shotmode != 0)) goto L11;
            P.g_shotdir = "shots/";
            B.Statement = 3467;
            if (!(global::Bolt.Blitz.FileCommands.FileType(B.Runtime, "shots") != 2)) goto L12;
            B.Statement = 3468;
            global::Bolt.Blitz.FileCommands.CreateDir(B.Runtime, "shots");
            L12: ;
            L11: ;
            return t4;
        }
    }

    public static int F_runautotest()
    {
        unchecked
        {
            int v0_f = default;
            int v1_fromn = default;
            int v2_ton = default;
            int v3_delivered = default;
            int v4_n = default;
            int t5 = default;
            v0_f = default(int);
            v1_fromn = default(int);
            v2_ton = default(int);
            v3_delivered = default(int);
            v4_n = default(int);
            t5 = default(int);
            if (!B.HasStack())
            {
                throw B.StackOverflow();
            }
            B.Statement = 3469;
            P.F_mainmenu();
            B.Statement = 3470;
            P.F_levelselect();
            B.Statement = 3471;
            P.F_garagescreen();
            B.Statement = 3472;
            P.F_settingsscreen();
            B.Statement = 3473;
            P.F_creditsscreen();
            B.Statement = 3474;
            P.F_startlevel(1);
            P.g_ingame = 1;
            v0_f = 1;
            goto L0;
            L1: ;
            B.Statement = 3477;
            P.F_playstep(0);
            v0_f = v0_f + 1;
            L0: ;
            if (!(v0_f > 60)) goto L1;
            B.Statement = 3479;
            P.F_updatecamera(1);
            B.Statement = 3480;
            P.F_drawlevel(0);
            B.Statement = 3481;
            P.F_drawhud();
            B.Statement = 3482;
            P.F_pausemenu();
            P.g_ingame = 0;
            B.Statement = 3484;
            P.F_endlevel();
            v1_fromn = 1;
            v2_ton = 8;
            if (!(P.g_cmdlevel > 0)) goto L2;
            v1_fromn = P.g_cmdlevel;
            v2_ton = P.g_cmdlevel;
            L2: ;
            v3_delivered = 0;
            v4_n = v1_fromn;
            goto L3;
            L4: ;
            B.Statement = 3492;
            if (!(P.F_autoplaylevel(v4_n) != 0)) goto L5;
            v3_delivered = v3_delivered + 1;
            L5: ;
            v4_n = v4_n + 1;
            L3: ;
            if (!(v4_n > v2_ton)) goto L4;
            if (!(P.g_cmdlevel == 0)) goto L6;
            B.Statement = 3496;
            P.F_endingscreen();
            B.Statement = 3497;
            P.F_levelselect();
            if (!(P.g_quicktest == 0)) goto L7;
            B.Statement = 3499;
            P.F_upgradebench();
            L7: ;
            L6: ;
            B.Statement = 3500;
            global::Bolt.Blitz.ConsoleCommands.Print(B.Runtime, "autotest done: " + global::Bolt.Blitz.BlitzConvert.ToString(v3_delivered) + " of " + global::Bolt.Blitz.BlitzConvert.ToString(v2_ton - v1_fromn + 1) + " delivered");
            B.KeepFrame();
            return t5;
        }
    }

    public static int F_autoplaylevel(int v0_n)
    {
        unchecked
        {
            int v1_f = default;
            int v2_limit = default;
            int v3_shotat = default;
            int v4_ok = default;
            int t5 = default;
            string t6 = default;
            v1_f = default(int);
            v2_limit = default(int);
            v3_shotat = default(int);
            v4_ok = default(int);
            t5 = default(int);
            P.g_upwheels = 0;
            P.g_upsprings = 0;
            P.g_upengine = 0;
            B.Statement = 3504;
            P.F_startlevel(v0_n);
            P.g_ingame = 1;
            v1_f = 1;
            goto L0;
            L1: ;
            B.Statement = 3507;
            P.F_playstep(0);
            v1_f = v1_f + 1;
            L0: ;
            if (!(v1_f > 60)) goto L1;
            B.Statement = 3509;
            P.F_updatecamera(1);
            v2_limit = 9000;
            v3_shotat = 300;
            if (!(P.g_quicktest != 0)) goto L2;
            v2_limit = 240;
            v3_shotat = 200;
            L2: ;
            v1_f = 0;
            L3: ;
            B.Statement = 3517;
            P.F_playstep(1);
            B.Statement = 3518;
            P.F_updatecamera(0);
            v1_f = v1_f + 1;
            B.Statement = 3520;
            if (!(((B.Modulo(v1_f, 8) == 0 ? 1 : 0) | (v1_f == v3_shotat ? 1 : 0)) != 0)) goto L4;
            B.Statement = 3521;
            P.F_drawlevel(v1_f);
            B.Statement = 3522;
            P.F_drawhud();
            if (!(v1_f == v3_shotat)) goto L5;
            B.Statement = 3524;
            P.F_shot("10-level" + global::Bolt.Blitz.BlitzConvert.ToString(v0_n));
            L5: ;
            B.Statement = 3525;
            P.F_updatemusic();
            B.Statement = 3526;
            global::Bolt.Blitz.GraphicsCommands.Flip(B.Runtime, 0);
            L4: ;
            if (!(((P.g_playresult != 0 ? 1 : 0) | (v1_f >= v2_limit ? 1 : 0)) != 0)) goto L6;
            goto L7;
            L6: ;
            goto L3;
            L7: ;
            B.Statement = 3529;
            P.F_stopengine();
            v4_ok = 0;
            if (!(P.g_playresult == 0)) goto L8;
            if (!(P.g_quicktest != 0)) goto L9;
            B.Statement = 3533;
            global::Bolt.Blitz.ConsoleCommands.Print(B.Runtime, "level " + global::Bolt.Blitz.BlitzConvert.ToString(v0_n) + " opened: " + P.g_lvlname);
            P.g_ingame = 0;
            t5 = 1;
            goto L10;
            L9: ;
            P.g_playresult = 2;
            P.g_failreason = "Out of time (150 seconds)";
            L8: ;
            if (!(P.g_playresult == 1)) goto L11;
            B.Statement = 3539;
            P.F_finishdelivered(v0_n);
            B.Statement = 3540;
            global::Bolt.Blitz.ConsoleCommands.Print(B.Runtime, "level " + global::Bolt.Blitz.BlitzConvert.ToString(v0_n) + " delivered: cargo " + global::Bolt.Blitz.BlitzConvert.ToString(P.g_cargokept) + "/" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_cargototal) + ", time " + B.At(P.F_formattime((float)P.g_levelframes / 60f), 3540) + ", medal " + B.At(P.F_medalname(P.g_resmedal), 3540) + ", frames " + global::Bolt.Blitz.BlitzConvert.ToString(P.g_levelframes));
            B.Statement = 3541;
            P.F_levelcompletescreen(v0_n, 0);
            v4_ok = 1;
            goto L12;
            L11: ;
            B.Statement = 3543;
            global::Bolt.Blitz.ConsoleCommands.Print(B.Runtime, "level " + global::Bolt.Blitz.BlitzConvert.ToString(v0_n) + " failed: " + P.g_failreason + ", cargo " + global::Bolt.Blitz.BlitzConvert.ToString(P.g_cargokept) + "/" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_cargototal) + ", frames " + global::Bolt.Blitz.BlitzConvert.ToString(P.g_levelframes));
            B.Statement = 3544;
            P.F_levelfailedscreen(v0_n);
            L12: ;
            P.g_ingame = 0;
            t5 = v4_ok;
            goto L10;
            L10: ;
            return t5;
        }
    }

    public static T Seq<T0, T>(T0 first, T value) => value;
}

public static class Game
{
    public static global::Bolt.Blitz.PrintedProgram Program() => new(P.Main_, P.NewRun, new string[] { "main.bb", "src/globals.bb", "src/audio.bb", "src/gfx.bb", "src/cart.bb", "src/world.bb", "src/play.bb", "src/levels.bb", "src/save.bb", "src/ui.bb", "src/screens.bb" }, Positions, false);

    public static global::System.ReadOnlySpan<int> Positions => new int[] {
        1, 3, 1, 1, 5, 1, 1, 5, 20, 1, 5, 36, 1, 5, 52, 1, 5, 64, 1, 5, 76, 1, 6, 1,
        1, 6, 21, 1, 6, 37, 1, 6, 53, 1, 7, 1, 1, 7, 19, 1, 7, 31, 1, 7, 43, 1, 7, 55,
        1, 7, 75, 1, 10, 1, 1, 10, 24, 1, 10, 46, 1, 13, 1, 1, 13, 24, 1, 13, 42, 1, 16, 1,
        1, 19, 1, 1, 19, 19, 1, 20, 1, 1, 23, 1, 1, 23, 26, 1, 23, 45, 1, 23, 63, 1, 23, 77,
        1, 23, 96, 1, 24, 1, 1, 27, 1, 1, 27, 25, 1, 28, 1, 1, 28, 19, 1, 29, 1, 1, 29, 22,
        1, 29, 37, 1, 30, 1, 1, 30, 22, 1, 31, 1, 1, 32, 1, 1, 33, 1, 1, 36, 1, 1, 36, 15,
        1, 39, 1, 1, 39, 17, 1, 39, 25, 1, 42, 1, 1, 42, 19, 1, 42, 28, 1, 42, 38, 1, 42, 48,
        1, 42, 58, 1, 42, 70, 1, 43, 1, 1, 43, 21, 1, 43, 34, 1, 43, 45, 1, 44, 1, 1, 44, 22,
        1, 44, 37, 1, 45, 1, 1, 46, 1, 1, 46, 21, 1, 46, 36, 1, 46, 47, 1, 46, 62, 1, 49, 1,
        1, 49, 16, 1, 49, 26, 1, 49, 36, 1, 49, 46, 1, 49, 58, 1, 49, 71, 1, 49, 83, 1, 50, 1,
        1, 50, 22, 1, 50, 38, 1, 50, 49, 1, 51, 1, 1, 51, 21, 1, 51, 33, 1, 52, 1, 1, 52, 20,
        1, 52, 31, 1, 52, 42, 1, 53, 1, 1, 56, 1, 1, 57, 1, 1, 57, 25, 1, 57, 45, 1, 57, 68,
        1, 58, 1, 1, 61, 1, 1, 62, 1, 1, 62, 22, 1, 62, 39, 1, 63, 1, 1, 64, 1, 1, 66, 1,
        1, 72, 1, 1, 77, 1, 1, 81, 1, 1, 85, 1, 1, 89, 1, 1, 94, 1, 1, 94, 18, 1, 94, 26,
        1, 94, 35, 1, 94, 43, 1, 94, 53, 1, 94, 63, 1, 94, 74, 1, 94, 84, 1, 94, 94, 1, 94, 105,
        1, 95, 1, 1, 95, 17, 1, 95, 26, 1, 95, 37, 1, 95, 48, 1, 95, 57, 1, 95, 66, 1, 95, 75,
        1, 96, 1, 1, 96, 19, 1, 96, 31, 1, 96, 42, 1, 96, 53, 1, 96, 65, 1, 99, 1, 1, 99, 19,
        1, 99, 28, 1, 99, 37, 1, 99, 48, 1, 100, 1, 1, 100, 18, 1, 100, 27, 1, 100, 36, 1, 100, 45,
        1, 100, 55, 1, 100, 65, 1, 100, 74, 1, 100, 82, 1, 100, 91, 1, 100, 101, 1, 100, 109, 1, 100, 118,
        1, 101, 1, 1, 101, 18, 1, 101, 27, 1, 101, 39, 2, 3, 1, 2, 9, 1, 2, 18, 1, 2, 26, 1,
        2, 36, 1, 2, 41, 1, 2, 52, 1, 2, 60, 1, 3, 5, 1, 3, 13, 1, 3, 19, 1, 3, 28, 1,
        3, 175, 1, 3, 187, 1, 3, 209, 1, 3, 209, 17, 3, 209, 27, 3, 210, 1, 3, 211, 1, 3, 255, 1,
        3, 262, 1, 3, 263, 1, 4, 9, 1, 4, 10, 1, 4, 11, 1, 4, 11, 21, 4, 11, 35, 4, 11, 49,
        4, 14, 1, 4, 36, 1, 4, 36, 17, 4, 37, 1, 4, 42, 1, 4, 79, 1, 4, 87, 1, 4, 91, 1,
        4, 99, 1, 4, 104, 1, 4, 109, 1, 4, 172, 1, 4, 179, 1, 4, 202, 1, 4, 207, 1, 4, 212, 1,
        4, 219, 1, 4, 230, 1, 5, 8, 1, 5, 8, 13, 5, 9, 1, 5, 10, 1, 5, 11, 1, 5, 11, 15,
        5, 13, 1, 5, 19, 1, 5, 26, 1, 5, 36, 1, 5, 46, 1, 5, 59, 1, 5, 74, 1, 5, 98, 1,
        5, 128, 1, 5, 150, 1, 5, 157, 1, 5, 163, 1, 5, 179, 1, 5, 189, 1, 5, 198, 1, 5, 208, 1,
        5, 213, 1, 5, 219, 1, 5, 248, 1, 5, 258, 1, 5, 275, 1, 5, 288, 1, 5, 298, 1, 5, 307, 1,
        5, 317, 1, 5, 325, 1, 5, 333, 1, 5, 339, 1, 5, 360, 1, 5, 381, 1, 5, 393, 1, 5, 417, 1,
        5, 432, 1, 5, 447, 1, 5, 455, 1, 6, 4, 1, 6, 5, 1, 6, 5, 24, 6, 5, 40, 6, 5, 58,
        6, 6, 1, 6, 7, 1, 6, 7, 19, 6, 7, 32, 6, 8, 1, 6, 9, 1, 6, 10, 1, 6, 14, 1,
        6, 19, 1, 6, 26, 1, 6, 34, 1, 6, 54, 1, 6, 83, 1, 6, 101, 1, 6, 148, 1, 6, 155, 1,
        6, 162, 1, 6, 193, 1, 6, 202, 1, 6, 210, 1, 6, 225, 1, 6, 240, 1, 6, 267, 1, 6, 308, 1,
        6, 320, 1, 6, 327, 1, 6, 338, 1, 6, 338, 19, 6, 338, 31, 6, 339, 1, 6, 352, 1, 6, 363, 1,
        6, 370, 1, 6, 377, 1, 6, 412, 1, 6, 412, 19, 6, 413, 1, 7, 8, 1, 7, 22, 1, 7, 39, 1,
        7, 55, 1, 7, 77, 1, 7, 100, 1, 7, 126, 1, 7, 150, 1, 7, 175, 1, 7, 200, 1, 7, 241, 1,
        8, 5, 1, 8, 14, 1, 8, 23, 1, 8, 28, 1, 8, 34, 1, 8, 41, 1, 8, 47, 1, 8, 53, 1,
        8, 71, 1, 8, 81, 1, 8, 111, 1, 8, 130, 1, 9, 3, 1, 9, 4, 1, 9, 5, 1, 9, 6, 1,
        9, 7, 1, 9, 8, 1, 9, 9, 1, 9, 9, 24, 9, 10, 1, 9, 12, 1, 9, 17, 1, 9, 27, 1,
        9, 43, 1, 9, 53, 1, 9, 61, 1, 9, 69, 1, 9, 88, 1, 9, 107, 1, 9, 113, 1, 9, 121, 1,
        9, 127, 1, 9, 137, 1, 9, 151, 1, 9, 157, 1, 9, 185, 1, 9, 191, 1, 9, 205, 1, 10, 5, 1,
        10, 5, 17, 10, 5, 29, 10, 6, 1, 10, 7, 1, 10, 8, 1, 10, 9, 1, 10, 9, 18, 10, 9, 26,
        10, 9, 35, 10, 10, 1, 10, 10, 13, 10, 10, 18, 10, 12, 1, 10, 12, 18, 10, 12, 28, 10, 12, 40,
        10, 14, 1, 10, 14, 20, 10, 14, 34, 10, 19, 1, 10, 28, 1, 10, 58, 1, 10, 73, 1, 10, 82, 1,
        10, 88, 1, 10, 94, 1, 10, 103, 1, 10, 110, 1, 10, 135, 1, 10, 142, 1, 10, 148, 1, 10, 154, 1,
        10, 172, 1, 10, 222, 1, 10, 261, 1, 10, 292, 1, 10, 318, 1, 10, 326, 1, 10, 370, 1, 10, 448, 1,
        10, 556, 1, 10, 560, 1, 10, 646, 1, 10, 652, 1, 10, 675, 1, 10, 680, 1, 10, 727, 1, 10, 749, 1,
        10, 757, 1, 10, 798, 1, 10, 821, 1, 10, 891, 1, 10, 905, 1, 10, 921, 1, 10, 991, 1, 10, 1037, 1,
        0, 19, 1, 0, 20, 1, 0, 21, 2, 0, 21, 21, 0, 21, 39, 0, 22, 1, 0, 23, 1, 0, 24, 2,
        0, 24, 27, 0, 25, 2, 0, 25, 17, 0, 25, 33, 0, 27, 2, 0, 28, 2, 0, 30, 1, 0, 31, 1,
        0, 33, 1, 0, 34, 1, 0, 36, 1, 0, 37, 1, 0, 38, 1, 0, 39, 1, 0, 40, 1, 0, 41, 1,
        0, 42, 1, 0, 44, 1, 0, 45, 2, 0, 46, 2, 0, 49, 1, 0, 49, 22, 0, 51, 1, 0, 52, 1,
        0, 53, 2, 0, 54, 12, 0, 56, 4, 0, 57, 4, 0, 57, 18, 0, 58, 12, 0, 59, 12, 0, 60, 12,
        0, 62, 4, 0, 62, 40, 0, 66, 1, 0, 72, 1, 0, 82, 1, 0, 109, 1, 0, 143, 1, 2, 4, 2,
        2, 5, 2, 2, 5, 27, 2, 6, 2, 2, 10, 2, 2, 10, 53, 2, 10, 102, 2, 11, 2, 2, 11, 48,
        2, 11, 96, 2, 12, 2, 2, 12, 52, 2, 12, 105, 2, 13, 2, 2, 13, 48, 2, 14, 2, 2, 15, 2,
        2, 15, 20, 2, 19, 2, 2, 19, 35, 2, 20, 2, 2, 21, 2, 2, 22, 2, 2, 27, 2, 2, 27, 24,
        2, 28, 2, 2, 28, 23, 2, 29, 2, 2, 29, 23, 2, 30, 2, 2, 31, 2, 2, 32, 2, 2, 33, 2,
        2, 37, 2, 2, 37, 24, 2, 37, 47, 2, 42, 2, 2, 42, 44, 2, 43, 2, 2, 43, 23, 2, 43, 45,
        2, 44, 2, 2, 45, 2, 2, 45, 20, 2, 46, 2, 2, 46, 41, 2, 47, 2, 2, 48, 2, 2, 48, 18,
        2, 53, 2, 2, 53, 22, 2, 54, 2, 2, 55, 3, 2, 57, 2, 2, 57, 18, 2, 61, 2, 2, 61, 16,
        2, 62, 2, 2, 62, 22, 2, 63, 2, 3, 6, 2, 3, 7, 2, 3, 8, 2, 3, 8, 21, 3, 9, 2,
        3, 14, 2, 3, 14, 39, 3, 15, 2, 3, 15, 18, 3, 20, 2, 3, 21, 2, 3, 21, 27, 3, 22, 2,
        3, 23, 2, 3, 23, 16, 3, 24, 2, 3, 24, 52, 3, 25, 2, 3, 30, 2, 3, 31, 2, 3, 32, 2,
        3, 32, 23, 3, 33, 2, 3, 35, 2, 3, 36, 2, 3, 37, 2, 3, 37, 24, 3, 38, 2, 3, 38, 24,
        3, 39, 2, 3, 39, 23, 3, 40, 2, 3, 42, 2, 3, 43, 2, 3, 44, 2, 3, 46, 2, 3, 47, 2,
        3, 47, 21, 3, 48, 2, 3, 48, 24, 3, 49, 2, 3, 51, 2, 3, 52, 2, 3, 52, 21, 3, 53, 2,
        3, 53, 21, 3, 54, 2, 3, 54, 24, 3, 55, 2, 3, 55, 22, 3, 56, 2, 3, 56, 24, 3, 56, 47,
        3, 56, 70, 3, 56, 93, 3, 57, 2, 3, 58, 2, 3, 59, 3, 3, 60, 3, 3, 61, 2, 3, 62, 2,
        3, 65, 2, 3, 66, 2, 3, 67, 3, 3, 68, 3, 3, 69, 3, 3, 69, 23, 3, 69, 43, 3, 69, 63,
        3, 71, 2, 3, 73, 2, 3, 74, 2, 3, 75, 3, 3, 76, 3, 3, 76, 23, 3, 76, 46, 3, 77, 3,
        3, 77, 24, 3, 78, 3, 3, 78, 23, 3, 78, 45, 3, 80, 2, 3, 82, 2, 3, 83, 2, 3, 84, 3,
        3, 85, 3, 3, 85, 25, 3, 86, 3, 3, 86, 25, 3, 87, 3, 3, 87, 25, 3, 87, 45, 3, 87, 65,
        3, 88, 3, 3, 88, 23, 3, 90, 2, 3, 93, 2, 3, 94, 2, 3, 95, 2, 3, 95, 22, 3, 96, 2,
        3, 96, 21, 3, 96, 42, 3, 97, 2, 3, 99, 2, 3, 100, 2, 3, 101, 2, 3, 102, 2, 3, 102, 19,
        3, 102, 46, 3, 103, 2, 3, 105, 2, 3, 106, 2, 3, 106, 22, 3, 107, 2, 3, 107, 24, 3, 108, 2,
        3, 108, 23, 3, 109, 2, 3, 109, 22, 3, 110, 2, 3, 112, 2, 3, 113, 2, 3, 114, 3, 3, 115, 3,
        3, 115, 24, 3, 116, 3, 3, 116, 24, 3, 117, 3, 3, 117, 25, 3, 119, 2, 3, 121, 2, 3, 122, 2,
        3, 122, 22, 3, 123, 2, 3, 124, 3, 3, 125, 4, 3, 125, 32, 3, 125, 57, 3, 126, 4, 3, 127, 3,
        3, 128, 2, 3, 129, 2, 3, 131, 2, 3, 132, 2, 3, 132, 22, 3, 133, 2, 3, 134, 2, 3, 134, 22,
        3, 134, 46, 3, 134, 67, 3, 134, 89, 3, 134, 111, 3, 135, 2, 3, 137, 2, 3, 138, 2, 3, 138, 24,
        3, 139, 2, 3, 140, 2, 3, 140, 24, 3, 142, 2, 3, 143, 2, 3, 144, 3, 3, 145, 3, 3, 145, 23,
        3, 146, 3, 3, 146, 23, 3, 147, 3, 3, 147, 23, 3, 149, 2, 3, 151, 2, 3, 152, 2, 3, 153, 3,
        3, 154, 3, 3, 154, 23, 3, 154, 47, 3, 155, 3, 3, 155, 23, 3, 157, 2, 3, 159, 2, 3, 160, 2,
        3, 161, 3, 3, 162, 3, 3, 162, 25, 3, 163, 3, 3, 163, 25, 3, 163, 50, 3, 163, 75, 3, 165, 2,
        3, 168, 2, 3, 168, 40, 3, 168, 80, 3, 169, 2, 3, 169, 41, 3, 169, 82, 3, 170, 2, 3, 170, 24,
        3, 170, 47, 3, 170, 69, 3, 170, 91, 3, 170, 114, 3, 172, 2, 3, 176, 2, 3, 177, 2, 3, 178, 2,
        3, 179, 2, 3, 180, 2, 3, 181, 2, 3, 182, 2, 3, 183, 2, 3, 188, 2, 3, 189, 2, 3, 189, 27,
        3, 190, 2, 3, 191, 2, 3, 192, 2, 3, 193, 3, 3, 194, 4, 3, 195, 4, 3, 196, 5, 3, 196, 41,
        3, 196, 70, 3, 197, 5, 3, 197, 27, 3, 198, 5, 3, 200, 3, 3, 201, 2, 3, 202, 2, 3, 203, 2,
        3, 212, 2, 3, 212, 67, 3, 213, 2, 3, 213, 23, 3, 214, 2, 3, 215, 2, 3, 215, 20, 3, 215, 36,
        3, 216, 2, 3, 216, 22, 3, 217, 2, 3, 218, 2, 3, 219, 2, 3, 219, 18, 3, 219, 37, 3, 220, 2,
        3, 221, 2, 3, 221, 27, 3, 222, 2, 3, 223, 2, 3, 224, 3, 3, 225, 3, 3, 226, 4, 3, 227, 4,
        3, 228, 4, 3, 229, 4, 3, 230, 5, 3, 232, 4, 3, 233, 4, 3, 234, 5, 3, 235, 5, 3, 236, 6,
        3, 237, 6, 3, 237, 29, 3, 240, 4, 3, 241, 4, 3, 242, 5, 3, 243, 4, 3, 245, 5, 3, 245, 35,
        3, 245, 59, 3, 246, 5, 3, 248, 3, 3, 249, 2, 3, 250, 2, 3, 251, 2, 3, 252, 2, 3, 256, 2,
        3, 257, 2, 3, 257, 16, 3, 258, 2, 3, 258, 16, 3, 259, 2, 4, 15, 2, 4, 16, 12, 4, 16, 32,
        4, 17, 12, 4, 17, 32, 4, 18, 12, 4, 18, 32, 4, 19, 13, 4, 19, 33, 4, 21, 2, 4, 22, 12,
        4, 23, 12, 4, 24, 12, 4, 25, 13, 4, 27, 2, 4, 28, 12, 4, 28, 40, 4, 29, 12, 4, 29, 46,
        4, 30, 12, 4, 30, 46, 4, 31, 13, 4, 31, 47, 4, 38, 2, 4, 39, 2, 4, 43, 2, 4, 44, 2,
        4, 45, 2, 4, 46, 2, 4, 47, 2, 4, 48, 2, 4, 49, 2, 4, 50, 2, 4, 51, 2, 4, 52, 2,
        4, 52, 32, 4, 52, 61, 4, 55, 2, 4, 56, 2, 4, 57, 2, 4, 58, 2, 4, 59, 2, 4, 60, 2,
        4, 61, 2, 4, 63, 2, 4, 64, 2, 4, 65, 2, 4, 66, 2, 4, 67, 2, 4, 68, 2, 4, 69, 2,
        4, 70, 2, 4, 73, 2, 4, 74, 2, 4, 76, 2, 4, 76, 21, 4, 76, 41, 4, 76, 64, 4, 80, 2,
        4, 81, 2, 4, 82, 2, 4, 83, 2, 4, 84, 2, 4, 88, 2, 4, 92, 2, 4, 92, 24, 4, 93, 2,
        4, 93, 24, 4, 93, 46, 4, 93, 66, 4, 94, 2, 4, 94, 21, 4, 94, 41, 4, 95, 2, 4, 100, 2,
        4, 105, 2, 4, 110, 2, 4, 110, 43, 4, 111, 2, 4, 113, 3, 4, 113, 30, 4, 114, 3, 4, 114, 22,
        4, 116, 3, 4, 116, 22, 4, 119, 2, 4, 121, 2, 4, 122, 2, 4, 122, 18, 4, 123, 2, 4, 123, 17,
        4, 125, 2, 4, 126, 2, 4, 129, 2, 4, 130, 2, 4, 131, 2, 4, 132, 3, 4, 133, 3, 4, 134, 3,
        4, 134, 25, 4, 135, 2, 4, 136, 3, 4, 137, 3, 4, 137, 25, 4, 140, 2, 4, 143, 2, 4, 144, 3,
        4, 149, 2, 4, 150, 3, 4, 150, 25, 4, 153, 3, 4, 154, 3, 4, 154, 21, 4, 155, 3, 4, 158, 2,
        4, 158, 34, 4, 161, 2, 4, 162, 3, 4, 163, 2, 4, 164, 3, 4, 166, 3, 4, 168, 2, 4, 173, 2,
        4, 173, 23, 4, 174, 2, 4, 175, 2, 4, 176, 2, 4, 182, 2, 4, 183, 2, 4, 184, 2, 4, 185, 2,
        4, 186, 3, 4, 186, 31, 4, 187, 2, 4, 188, 3, 4, 190, 4, 4, 191, 3, 4, 192, 4, 4, 196, 3,
        4, 196, 25, 4, 198, 2, 4, 198, 17, 4, 199, 2, 4, 203, 2, 4, 203, 16, 4, 204, 2, 4, 208, 2,
        4, 208, 16, 4, 209, 2, 4, 213, 2, 4, 213, 17, 4, 214, 2, 4, 214, 17, 4, 215, 2, 4, 220, 2,
        4, 220, 22, 4, 221, 2, 4, 222, 2, 4, 223, 2, 4, 224, 2, 4, 225, 2, 4, 226, 2, 4, 226, 24,
        4, 231, 2, 4, 231, 23, 4, 231, 38, 4, 232, 2, 4, 232, 16, 4, 233, 2, 4, 233, 27, 4, 234, 2,
        4, 234, 18, 4, 235, 2, 4, 235, 19, 4, 235, 44, 4, 236, 2, 4, 237, 3, 4, 238, 3, 4, 239, 3,
        4, 239, 17, 4, 240, 3, 4, 240, 37, 4, 241, 3, 4, 242, 3, 4, 243, 3, 4, 243, 13, 4, 244, 2,
        5, 20, 2, 5, 21, 2, 5, 21, 11, 5, 21, 20, 5, 22, 2, 5, 23, 2, 5, 27, 2, 5, 27, 27,
        5, 28, 2, 5, 29, 3, 5, 29, 27, 5, 31, 2, 5, 31, 15, 5, 31, 28, 5, 32, 2, 5, 32, 11,
        5, 37, 2, 5, 38, 2, 5, 39, 2, 5, 40, 3, 5, 41, 2, 5, 42, 2, 5, 47, 2, 5, 48, 2,
        5, 48, 18, 5, 49, 2, 5, 51, 3, 5, 52, 3, 5, 53, 3, 5, 54, 3, 5, 55, 2, 5, 60, 2,
        5, 61, 2, 5, 61, 18, 5, 62, 2, 5, 63, 2, 5, 64, 3, 5, 65, 3, 5, 66, 3, 5, 67, 3,
        5, 68, 2, 5, 69, 2, 5, 75, 2, 5, 76, 2, 5, 76, 18, 5, 78, 2, 5, 79, 3, 5, 79, 30,
        5, 79, 63, 5, 79, 89, 5, 80, 3, 5, 82, 2, 5, 83, 3, 5, 84, 3, 5, 85, 2, 5, 86, 2,
        5, 88, 2, 5, 89, 2, 5, 91, 2, 5, 92, 2, 5, 93, 2, 5, 94, 2, 5, 99, 2, 5, 99, 18,
        5, 100, 2, 5, 101, 2, 5, 102, 2, 5, 103, 2, 5, 104, 2, 5, 105, 2, 5, 105, 18, 5, 106, 2,
        5, 107, 3, 5, 108, 3, 5, 109, 3, 5, 109, 17, 5, 110, 3, 5, 111, 3, 5, 111, 17, 5, 112, 3,
        5, 113, 3, 5, 114, 3, 5, 115, 3, 5, 116, 3, 5, 116, 17, 5, 116, 53, 5, 117, 3, 5, 117, 17,
        5, 118, 3, 5, 119, 3, 5, 119, 16, 5, 119, 30, 5, 120, 3, 5, 121, 3, 5, 121, 13, 5, 122, 2,
        5, 123, 2, 5, 129, 2, 5, 130, 2, 5, 130, 18, 5, 132, 2, 5, 133, 2, 5, 134, 2, 5, 135, 2,
        5, 135, 24, 5, 136, 2, 5, 137, 2, 5, 137, 16, 5, 138, 2, 5, 139, 2, 5, 140, 2, 5, 141, 2,
        5, 142, 2, 5, 143, 2, 5, 144, 2, 5, 145, 2, 5, 145, 15, 5, 145, 29, 5, 145, 42, 5, 145, 53,
        5, 146, 2, 5, 151, 2, 5, 152, 2, 5, 152, 22, 5, 152, 55, 5, 153, 2, 5, 158, 2, 5, 159, 3,
        5, 160, 2, 5, 164, 2, 5, 164, 16, 5, 165, 2, 5, 166, 2, 5, 166, 16, 5, 167, 2, 5, 168, 2,
        5, 169, 2, 5, 170, 2, 5, 171, 3, 5, 172, 3, 5, 174, 2, 5, 175, 2, 5, 175, 15, 5, 175, 29,
        5, 180, 2, 5, 181, 2, 5, 181, 16, 5, 182, 2, 5, 183, 2, 5, 184, 2, 5, 185, 2, 5, 185, 15,
        5, 185, 29, 5, 190, 2, 5, 191, 3, 5, 192, 3, 5, 193, 3, 5, 194, 2, 5, 199, 2, 5, 200, 2,
        5, 201, 3, 5, 202, 3, 5, 203, 3, 5, 204, 3, 5, 205, 2, 5, 209, 2, 5, 209, 20, 5, 214, 2,
        5, 215, 2, 5, 220, 2, 5, 221, 3, 5, 222, 3, 5, 223, 2, 5, 224, 2, 5, 226, 2, 5, 227, 2,
        5, 228, 2, 5, 229, 2, 5, 230, 2, 5, 231, 3, 5, 231, 35, 5, 232, 2, 5, 234, 2, 5, 235, 2,
        5, 236, 2, 5, 237, 3, 5, 238, 3, 5, 239, 3, 5, 240, 4, 5, 241, 4, 5, 241, 14, 5, 242, 4,
        5, 242, 27, 5, 242, 45, 5, 242, 62, 5, 242, 80, 5, 244, 3, 5, 245, 2, 5, 249, 2, 5, 249, 27,
        5, 249, 38, 5, 250, 2, 5, 250, 27, 5, 250, 38, 5, 251, 2, 5, 251, 27, 5, 251, 38, 5, 252, 2,
        5, 252, 33, 5, 252, 44, 5, 253, 2, 5, 253, 29, 5, 253, 40, 5, 254, 2, 5, 254, 11, 5, 259, 2,
        5, 259, 17, 5, 260, 2, 5, 260, 21, 5, 261, 2, 5, 261, 26, 5, 262, 2, 5, 262, 42, 5, 263, 2,
        5, 264, 3, 5, 265, 2, 5, 266, 2, 5, 267, 3, 5, 268, 2, 5, 269, 2, 5, 269, 27, 5, 270, 2,
        5, 271, 2, 5, 276, 2, 5, 277, 3, 5, 278, 4, 5, 279, 4, 5, 280, 5, 5, 281, 4, 5, 283, 2,
        5, 289, 2, 5, 290, 3, 5, 291, 3, 5, 291, 13, 5, 292, 3, 5, 292, 27, 5, 293, 3, 5, 293, 23,
        5, 294, 3, 5, 294, 28, 5, 294, 38, 5, 294, 48, 5, 294, 58, 5, 295, 2, 5, 299, 2, 5, 300, 3,
        5, 301, 3, 5, 301, 27, 5, 302, 3, 5, 303, 3, 5, 303, 23, 5, 304, 2, 5, 308, 2, 5, 309, 3,
        5, 310, 3, 5, 311, 2, 5, 318, 2, 5, 319, 12, 5, 320, 12, 5, 322, 2, 5, 326, 2, 5, 327, 12,
        5, 328, 12, 5, 330, 2, 5, 334, 2, 5, 334, 16, 5, 335, 2, 5, 335, 16, 5, 336, 2, 5, 340, 2,
        5, 341, 2, 5, 342, 3, 5, 343, 3, 5, 344, 3, 5, 345, 2, 5, 346, 2, 5, 348, 3, 5, 349, 3,
        5, 350, 4, 5, 351, 4, 5, 351, 19, 5, 352, 4, 5, 353, 4, 5, 354, 4, 5, 355, 3, 5, 361, 2,
        5, 361, 15, 5, 361, 19, 5, 361, 25, 5, 361, 32, 5, 362, 2, 5, 363, 3, 5, 363, 21, 5, 363, 34,
        5, 363, 53, 5, 363, 67, 5, 363, 79, 5, 363, 98, 5, 364, 3, 5, 364, 12, 5, 364, 15, 5, 365, 3,
        5, 366, 13, 5, 366, 31, 5, 366, 40, 5, 366, 49, 5, 366, 61, 5, 366, 70, 5, 366, 79, 5, 367, 13,
        5, 367, 31, 5, 367, 41, 5, 367, 51, 5, 367, 64, 5, 367, 74, 5, 367, 84, 5, 368, 14, 5, 368, 32,
        5, 368, 42, 5, 368, 52, 5, 368, 65, 5, 368, 75, 5, 368, 85, 5, 370, 3, 5, 372, 3, 5, 373, 3,
        5, 374, 4, 5, 375, 4, 5, 376, 4, 5, 376, 20, 5, 377, 3, 5, 378, 2, 5, 382, 2, 5, 382, 21,
        5, 383, 2, 5, 384, 3, 5, 385, 3, 5, 386, 3, 5, 386, 21, 5, 387, 3, 5, 388, 3, 5, 388, 19,
        5, 388, 51, 5, 389, 2, 5, 394, 2, 5, 394, 12, 5, 394, 16, 5, 394, 20, 5, 394, 24, 5, 394, 28,
        5, 394, 32, 5, 394, 36, 5, 394, 40, 5, 395, 2, 5, 396, 3, 5, 396, 13, 5, 396, 23, 5, 396, 33,
        5, 396, 43, 5, 396, 53, 5, 396, 63, 5, 396, 73, 5, 396, 83, 5, 397, 2, 5, 398, 3, 5, 398, 14,
        5, 398, 25, 5, 398, 35, 5, 398, 46, 5, 398, 57, 5, 398, 67, 5, 398, 78, 5, 398, 88, 5, 400, 3,
        5, 400, 13, 5, 400, 24, 5, 400, 34, 5, 400, 45, 5, 400, 56, 5, 400, 66, 5, 400, 77, 5, 400, 87,
        5, 402, 2, 5, 403, 2, 5, 404, 2, 5, 405, 3, 5, 406, 3, 5, 407, 3, 5, 408, 4, 5, 408, 23,
        5, 409, 4, 5, 409, 23, 5, 409, 44, 5, 410, 4, 5, 410, 23, 5, 411, 4, 5, 411, 41, 5, 413, 2,
        5, 418, 2, 5, 419, 2, 5, 420, 3, 5, 421, 4, 5, 423, 5, 5, 424, 5, 5, 424, 29, 5, 424, 64,
        5, 424, 105, 5, 426, 5, 5, 429, 2, 5, 433, 2, 5, 434, 3, 5, 435, 3, 5, 436, 4, 5, 438, 5,
        5, 438, 22, 5, 438, 44, 5, 439, 5, 5, 440, 5, 5, 440, 24, 5, 442, 4, 5, 444, 2, 5, 448, 2,
        5, 449, 3, 5, 450, 4, 5, 452, 2, 5, 456, 2, 5, 457, 2, 6, 15, 2, 6, 16, 2, 6, 16, 21,
        6, 16, 40, 6, 16, 59, 6, 16, 78, 6, 16, 97, 6, 20, 2, 6, 20, 16, 6, 21, 2, 6, 22, 2,
        6, 27, 2, 6, 27, 29, 6, 28, 2, 6, 28, 23, 6, 28, 50, 6, 28, 77, 6, 29, 2, 6, 35, 2,
        6, 36, 2, 6, 37, 2, 6, 37, 17, 6, 37, 30, 6, 37, 45, 6, 38, 2, 6, 38, 21, 6, 39, 2,
        6, 39, 14, 6, 40, 2, 6, 41, 2, 6, 42, 2, 6, 42, 18, 6, 43, 2, 6, 44, 2, 6, 45, 2,
        6, 46, 2, 6, 47, 2, 6, 48, 2, 6, 48, 20, 6, 48, 47, 6, 48, 65, 6, 49, 2, 6, 49, 17,
        6, 49, 34, 6, 50, 2, 6, 51, 2, 6, 51, 33, 6, 55, 2, 6, 55, 28, 6, 55, 53, 6, 56, 2,
        6, 57, 2, 6, 58, 3, 6, 59, 3, 6, 60, 3, 6, 60, 14, 6, 61, 3, 6, 62, 23, 6, 62, 40,
        6, 63, 24, 6, 63, 42, 6, 64, 14, 6, 64, 31, 6, 66, 3, 6, 67, 4, 6, 68, 24, 6, 69, 25,
        6, 70, 15, 6, 73, 3, 6, 74, 3, 6, 75, 3, 6, 75, 30, 6, 76, 3, 6, 76, 31, 6, 77, 3,
        6, 78, 3, 6, 79, 3, 6, 80, 2, 6, 84, 2, 6, 85, 2, 6, 86, 3, 6, 86, 18, 6, 87, 3,
        6, 88, 2, 6, 89, 2, 6, 90, 3, 6, 91, 2, 6, 92, 2, 6, 93, 3, 6, 93, 20, 6, 93, 40,
        6, 94, 2, 6, 95, 2, 6, 95, 16, 6, 95, 33, 6, 96, 2, 6, 96, 16, 6, 96, 33, 6, 97, 2,
        6, 102, 2, 6, 103, 3, 6, 104, 4, 6, 106, 4, 6, 109, 3, 6, 109, 17, 6, 109, 30, 6, 111, 2,
        6, 112, 3, 6, 112, 17, 6, 112, 30, 6, 114, 2, 6, 115, 2, 6, 116, 2, 6, 117, 2, 6, 117, 69,
        6, 118, 2, 6, 119, 2, 6, 120, 2, 6, 121, 2, 6, 122, 2, 6, 122, 37, 6, 123, 2, 6, 124, 2,
        6, 124, 36, 6, 127, 2, 6, 127, 31, 6, 128, 2, 6, 129, 3, 6, 130, 3, 6, 131, 4, 6, 131, 26,
        6, 131, 61, 6, 131, 90, 6, 133, 3, 6, 135, 2, 6, 137, 3, 6, 138, 3, 6, 139, 3, 6, 140, 3,
        6, 141, 3, 6, 143, 2, 6, 143, 24, 6, 143, 53, 6, 143, 94, 6, 143, 113, 6, 144, 2, 6, 144, 32,
        6, 144, 61, 6, 144, 107, 6, 144, 126, 6, 145, 2, 6, 145, 23, 6, 145, 52, 6, 145, 97, 6, 145, 116,
        6, 149, 2, 6, 150, 2, 6, 151, 2, 6, 156, 2, 6, 157, 2, 6, 157, 48, 6, 158, 2, 6, 158, 41,
        6, 159, 2, 6, 163, 2, 6, 164, 3, 6, 165, 4, 6, 165, 39, 6, 166, 4, 6, 167, 5, 6, 167, 30,
        6, 168, 5, 6, 169, 5, 6, 170, 6, 6, 170, 30, 6, 171, 6, 6, 172, 7, 6, 174, 5, 6, 175, 6,
        6, 176, 6, 6, 176, 36, 6, 177, 6, 6, 180, 4, 6, 180, 23, 6, 180, 36, 6, 181, 4, 6, 182, 5,
        6, 182, 22, 6, 182, 43, 6, 183, 5, 6, 184, 6, 6, 185, 6, 6, 185, 34, 6, 186, 6, 6, 190, 2,
        6, 194, 2, 6, 195, 2, 6, 196, 2, 6, 196, 20, 6, 197, 2, 6, 197, 15, 6, 198, 2, 6, 198, 30,
        6, 203, 2, 6, 204, 3, 6, 205, 4, 6, 205, 25, 6, 205, 38, 6, 205, 66, 6, 207, 2, 6, 211, 2,
        6, 211, 31, 6, 212, 2, 6, 213, 3, 6, 214, 4, 6, 215, 5, 6, 215, 17, 6, 216, 5, 6, 217, 5,
        6, 220, 2, 6, 226, 2, 6, 226, 31, 6, 227, 2, 6, 228, 2, 6, 229, 2, 6, 230, 3, 6, 230, 15,
        6, 232, 3, 6, 233, 3, 6, 235, 2, 6, 235, 28, 6, 241, 2, 6, 242, 2, 6, 243, 2, 6, 244, 2,
        6, 245, 2, 6, 246, 2, 6, 247, 2, 6, 248, 2, 6, 249, 2, 6, 250, 2, 6, 251, 2, 6, 252, 2,
        6, 253, 2, 6, 254, 3, 6, 254, 18, 6, 255, 2, 6, 256, 2, 6, 257, 2, 6, 258, 2, 6, 259, 3,
        6, 260, 3, 6, 261, 3, 6, 262, 3, 6, 264, 2, 6, 268, 2, 6, 269, 2, 6, 271, 2, 6, 271, 21,
        6, 272, 2, 6, 272, 21, 6, 273, 2, 6, 273, 24, 6, 274, 2, 6, 274, 24, 6, 276, 2, 6, 277, 2,
        6, 278, 3, 6, 279, 3, 6, 279, 33, 6, 280, 3, 6, 280, 32, 6, 281, 3, 6, 282, 3, 6, 283, 4,
        6, 284, 4, 6, 285, 5, 6, 285, 38, 6, 286, 4, 6, 288, 3, 6, 289, 2, 6, 291, 2, 6, 291, 21,
        6, 292, 2, 6, 292, 21, 6, 293, 2, 6, 294, 2, 6, 294, 23, 6, 296, 2, 6, 296, 21, 6, 297, 2,
        6, 297, 23, 6, 298, 2, 6, 298, 21, 6, 299, 2, 6, 299, 21, 6, 299, 43, 6, 300, 2, 6, 301, 3,
        6, 302, 3, 6, 303, 3, 6, 303, 22, 6, 304, 3, 6, 304, 25, 6, 309, 2, 6, 309, 17, 6, 310, 2,
        6, 311, 2, 6, 311, 24, 6, 311, 42, 6, 312, 2, 6, 313, 2, 6, 313, 17, 6, 314, 2, 6, 321, 2,
        6, 321, 20, 6, 322, 2, 6, 322, 44, 6, 323, 2, 6, 323, 51, 6, 324, 2, 6, 328, 2, 6, 329, 12,
        6, 330, 12, 6, 331, 12, 6, 333, 2, 6, 340, 2, 6, 341, 2, 6, 342, 3, 6, 343, 4, 6, 343, 33,
        6, 343, 65, 6, 345, 2, 6, 346, 2, 6, 347, 2, 6, 348, 2, 6, 348, 24, 6, 349, 2, 6, 353, 2,
        6, 354, 12, 6, 355, 12, 6, 356, 12, 6, 358, 2, 6, 364, 2, 6, 365, 3, 6, 365, 44, 6, 366, 2,
        6, 367, 2, 6, 371, 2, 6, 372, 3, 6, 372, 44, 6, 373, 2, 6, 374, 2, 6, 378, 2, 6, 378, 16,
        6, 378, 29, 6, 379, 2, 6, 381, 3, 6, 382, 3, 6, 383, 3, 6, 383, 41, 6, 384, 3, 6, 386, 2,
        6, 386, 31, 6, 386, 49, 6, 387, 2, 6, 388, 2, 6, 390, 3, 6, 391, 3, 6, 393, 3, 6, 393, 104,
        6, 394, 3, 6, 394, 22, 6, 395, 3, 6, 395, 23, 6, 397, 3, 6, 398, 3, 6, 398, 26, 6, 399, 3,
        6, 399, 26, 6, 400, 3, 6, 402, 2, 6, 402, 26, 6, 403, 2, 6, 403, 26, 6, 405, 2, 6, 405, 18,
        6, 406, 2, 6, 406, 56, 6, 414, 2, 6, 414, 14, 6, 415, 2, 6, 416, 3, 6, 417, 4, 6, 417, 19,
        6, 417, 35, 6, 418, 4, 6, 419, 14, 6, 420, 14, 6, 421, 14, 6, 425, 4, 6, 426, 4, 6, 427, 4,
        6, 428, 4, 6, 428, 13, 6, 428, 25, 6, 429, 4, 6, 430, 5, 6, 431, 5, 6, 431, 57, 6, 432, 5,
        6, 432, 60, 6, 433, 4, 6, 434, 4, 6, 435, 4, 6, 437, 4, 6, 438, 4, 6, 439, 4, 6, 439, 21,
        6, 439, 32, 6, 440, 4, 6, 441, 5, 6, 442, 5, 6, 443, 5, 6, 443, 37, 6, 443, 49, 6, 444, 5,
        6, 444, 21, 6, 445, 5, 6, 445, 39, 6, 446, 4, 6, 447, 4, 6, 448, 4, 6, 449, 4, 6, 450, 14,
        6, 451, 14, 6, 452, 14, 6, 454, 4, 6, 455, 4, 6, 456, 3, 6, 457, 2, 6, 458, 2, 6, 458, 17,
        6, 458, 33, 7, 9, 2, 7, 10, 12, 7, 11, 12, 7, 12, 12, 7, 13, 12, 7, 14, 12, 7, 15, 12,
        7, 16, 12, 7, 17, 12, 7, 19, 2, 7, 23, 2, 7, 24, 2, 7, 25, 2, 7, 26, 12, 7, 27, 12,
        7, 28, 12, 7, 29, 12, 7, 30, 12, 7, 31, 12, 7, 32, 12, 7, 33, 13, 7, 34, 13, 7, 40, 2,
        7, 41, 2, 7, 42, 2, 7, 42, 21, 7, 43, 2, 7, 44, 2, 7, 45, 2, 7, 46, 2, 7, 47, 2,
        7, 48, 2, 7, 49, 2, 7, 50, 2, 7, 51, 2, 7, 56, 2, 7, 57, 2, 7, 58, 2, 7, 58, 21,
        7, 59, 2, 7, 60, 2, 7, 61, 2, 7, 62, 2, 7, 63, 2, 7, 64, 2, 7, 65, 2, 7, 66, 2,
        7, 67, 2, 7, 68, 2, 7, 69, 2, 7, 70, 2, 7, 71, 2, 7, 72, 2, 7, 73, 2, 7, 78, 2,
        7, 79, 2, 7, 80, 2, 7, 80, 21, 7, 81, 2, 7, 82, 2, 7, 83, 2, 7, 84, 2, 7, 85, 2,
        7, 86, 2, 7, 87, 2, 7, 88, 2, 7, 89, 2, 7, 90, 2, 7, 91, 2, 7, 92, 2, 7, 93, 2,
        7, 94, 2, 7, 95, 2, 7, 96, 2, 7, 101, 2, 7, 102, 2, 7, 103, 2, 7, 103, 21, 7, 104, 2,
        7, 105, 2, 7, 106, 2, 7, 107, 2, 7, 108, 2, 7, 109, 2, 7, 110, 2, 7, 111, 2, 7, 112, 2,
        7, 113, 2, 7, 114, 2, 7, 115, 2, 7, 116, 2, 7, 117, 2, 7, 118, 2, 7, 119, 2, 7, 120, 2,
        7, 121, 2, 7, 122, 2, 7, 127, 2, 7, 128, 2, 7, 129, 2, 7, 129, 21, 7, 130, 2, 7, 131, 2,
        7, 132, 2, 7, 133, 2, 7, 134, 2, 7, 135, 2, 7, 136, 2, 7, 137, 2, 7, 138, 2, 7, 139, 2,
        7, 140, 2, 7, 141, 2, 7, 142, 2, 7, 143, 2, 7, 144, 2, 7, 145, 2, 7, 146, 2, 7, 151, 2,
        7, 152, 2, 7, 153, 2, 7, 153, 21, 7, 154, 2, 7, 155, 2, 7, 156, 2, 7, 157, 2, 7, 158, 2,
        7, 159, 2, 7, 160, 2, 7, 161, 2, 7, 162, 2, 7, 163, 2, 7, 164, 2, 7, 165, 2, 7, 166, 2,
        7, 167, 2, 7, 168, 2, 7, 169, 2, 7, 170, 2, 7, 171, 2, 7, 176, 2, 7, 176, 17, 7, 177, 2,
        7, 178, 2, 7, 179, 2, 7, 179, 21, 7, 180, 2, 7, 181, 2, 7, 182, 2, 7, 183, 2, 7, 184, 2,
        7, 185, 2, 7, 186, 2, 7, 187, 2, 7, 188, 2, 7, 189, 2, 7, 190, 2, 7, 191, 2, 7, 192, 2,
        7, 193, 2, 7, 194, 2, 7, 195, 2, 7, 196, 2, 7, 201, 2, 7, 202, 2, 7, 203, 2, 7, 204, 2,
        7, 204, 21, 7, 205, 2, 7, 206, 2, 7, 207, 2, 7, 208, 2, 7, 209, 2, 7, 210, 2, 7, 211, 2,
        7, 212, 2, 7, 213, 2, 7, 214, 2, 7, 215, 2, 7, 216, 2, 7, 217, 2, 7, 218, 2, 7, 219, 2,
        7, 220, 2, 7, 221, 2, 7, 222, 2, 7, 223, 2, 7, 224, 2, 7, 225, 2, 7, 226, 2, 7, 227, 2,
        7, 228, 2, 7, 229, 2, 7, 230, 2, 7, 231, 2, 7, 232, 2, 7, 233, 2, 7, 234, 2, 7, 235, 2,
        7, 236, 2, 7, 237, 2, 7, 242, 2, 7, 243, 2, 7, 244, 2, 7, 245, 2, 7, 246, 2, 8, 6, 2,
        8, 7, 12, 8, 8, 12, 8, 9, 12, 8, 11, 2, 8, 15, 2, 8, 16, 12, 8, 17, 12, 8, 18, 12,
        8, 20, 2, 8, 24, 2, 8, 24, 29, 8, 25, 2, 8, 29, 2, 8, 29, 17, 8, 30, 2, 8, 30, 17,
        8, 31, 2, 8, 35, 2, 8, 35, 17, 8, 36, 2, 8, 36, 17, 8, 37, 2, 8, 42, 2, 8, 43, 2,
        8, 43, 16, 8, 44, 2, 8, 48, 2, 8, 49, 2, 8, 49, 16, 8, 50, 2, 8, 54, 2, 8, 54, 32,
        8, 55, 2, 8, 55, 40, 8, 56, 2, 8, 57, 2, 8, 57, 16, 8, 58, 2, 8, 59, 3, 8, 59, 18,
        8, 60, 3, 8, 61, 3, 8, 61, 25, 8, 62, 3, 8, 63, 19, 8, 64, 19, 8, 65, 20, 8, 68, 2,
        8, 72, 2, 8, 72, 32, 8, 73, 2, 8, 74, 2, 8, 74, 16, 8, 75, 2, 8, 76, 2, 8, 77, 2,
        8, 78, 2, 8, 82, 2, 8, 82, 32, 8, 83, 2, 8, 83, 40, 8, 84, 2, 8, 85, 2, 8, 85, 16,
        8, 86, 2, 8, 87, 3, 8, 87, 18, 8, 88, 3, 8, 89, 3, 8, 89, 25, 8, 90, 3, 8, 91, 22,
        8, 92, 22, 8, 93, 19, 8, 94, 20, 8, 95, 20, 8, 96, 21, 8, 97, 20, 8, 99, 5, 8, 99, 34,
        8, 99, 55, 8, 99, 91, 8, 100, 5, 8, 100, 33, 8, 100, 54, 8, 100, 90, 8, 101, 5, 8, 101, 34,
        8, 101, 55, 8, 101, 91, 8, 104, 2, 8, 106, 2, 8, 107, 3, 8, 107, 28, 8, 107, 46, 8, 108, 2,
        8, 112, 2, 8, 112, 32, 8, 113, 2, 8, 114, 2, 8, 114, 16, 8, 115, 2, 8, 116, 2, 8, 117, 2,
        8, 118, 2, 8, 119, 2, 8, 120, 2, 8, 121, 2, 8, 122, 2, 8, 123, 3, 8, 124, 3, 8, 125, 3,
        8, 126, 2, 8, 127, 2, 8, 131, 2, 8, 131, 17, 8, 131, 36, 8, 131, 48, 8, 132, 2, 8, 132, 17,
        8, 132, 33, 8, 133, 2, 8, 134, 3, 8, 134, 22, 8, 134, 40, 8, 135, 2, 8, 136, 2, 9, 13, 2,
        9, 18, 2, 9, 19, 2, 9, 19, 20, 9, 20, 2, 9, 20, 16, 9, 21, 2, 9, 21, 16, 9, 22, 2,
        9, 22, 16, 9, 23, 2, 9, 23, 16, 9, 24, 2, 9, 28, 2, 9, 29, 2, 9, 30, 2, 9, 31, 2,
        9, 32, 2, 9, 33, 2, 9, 34, 2, 9, 35, 2, 9, 35, 22, 9, 36, 2, 9, 36, 24, 9, 37, 2,
        9, 37, 22, 9, 38, 2, 9, 38, 23, 9, 39, 2, 9, 39, 24, 9, 40, 2, 9, 40, 23, 9, 44, 2,
        9, 44, 23, 9, 45, 2, 9, 45, 19, 9, 45, 31, 9, 46, 2, 9, 47, 2, 9, 48, 2, 9, 49, 2,
        9, 54, 2, 9, 54, 20, 9, 55, 2, 9, 55, 20, 9, 56, 2, 9, 56, 28, 9, 56, 47, 9, 57, 2,
        9, 57, 18, 9, 62, 2, 9, 62, 20, 9, 63, 2, 9, 63, 21, 9, 64, 2, 9, 64, 23, 9, 65, 2,
        9, 65, 22, 9, 70, 2, 9, 71, 3, 9, 71, 23, 9, 72, 3, 9, 74, 2, 9, 74, 12, 9, 74, 16,
        9, 75, 2, 9, 76, 12, 9, 76, 23, 9, 76, 34, 9, 77, 12, 9, 77, 23, 9, 77, 34, 9, 78, 13,
        9, 78, 24, 9, 78, 35, 9, 80, 2, 9, 80, 42, 9, 81, 2, 9, 81, 21, 9, 82, 2, 9, 82, 54,
        9, 89, 2, 9, 90, 2, 9, 91, 2, 9, 92, 2, 9, 93, 2, 9, 94, 2, 9, 95, 2, 9, 96, 2,
        9, 96, 18, 9, 96, 32, 9, 97, 2, 9, 97, 17, 9, 97, 33, 9, 98, 2, 9, 98, 17, 9, 98, 33,
        9, 99, 2, 9, 99, 18, 9, 100, 2, 9, 100, 23, 9, 101, 2, 9, 101, 17, 9, 102, 2, 9, 102, 17,
        9, 103, 2, 9, 103, 17, 9, 104, 2, 9, 108, 2, 9, 109, 2, 9, 114, 2, 9, 114, 27, 9, 115, 2,
        9, 116, 2, 9, 116, 24, 9, 117, 2, 9, 117, 25, 9, 118, 2, 9, 122, 2, 9, 122, 27, 9, 123, 2,
        9, 128, 2, 9, 129, 2, 9, 130, 3, 9, 132, 3, 9, 138, 2, 9, 139, 2, 9, 140, 2, 9, 141, 3,
        9, 142, 3, 9, 143, 4, 9, 143, 25, 9, 144, 4, 9, 144, 22, 9, 146, 4, 9, 146, 26, 9, 148, 2,
        9, 152, 2, 9, 153, 2, 9, 158, 2, 9, 158, 19, 9, 159, 2, 9, 160, 2, 9, 161, 2, 9, 162, 3,
        9, 163, 3, 9, 163, 31, 9, 164, 3, 9, 165, 3, 9, 166, 3, 9, 167, 3, 9, 167, 19, 9, 167, 41,
        9, 168, 3, 9, 169, 3, 9, 169, 38, 9, 170, 3, 9, 171, 3, 9, 172, 3, 9, 173, 4, 9, 174, 4,
        9, 176, 3, 9, 177, 4, 9, 178, 4, 9, 186, 2, 9, 187, 2, 9, 188, 2, 9, 188, 18, 9, 192, 2,
        9, 192, 78, 9, 193, 2, 9, 194, 2, 9, 195, 2, 9, 195, 20, 9, 196, 2, 9, 197, 2, 9, 197, 23,
        9, 198, 2, 9, 199, 2, 9, 200, 2, 9, 201, 2, 9, 206, 2, 9, 207, 3, 9, 208, 3, 9, 210, 3,
        10, 20, 2, 10, 21, 3, 10, 22, 3, 10, 23, 3, 10, 24, 2, 10, 29, 2, 10, 29, 26, 10, 30, 2,
        10, 31, 3, 10, 31, 27, 10, 32, 3, 10, 32, 27, 10, 33, 2, 10, 34, 2, 10, 35, 3, 10, 36, 3,
        10, 37, 4, 10, 38, 4, 10, 38, 26, 10, 39, 4, 10, 40, 5, 10, 41, 5, 10, 43, 3, 10, 44, 3,
        10, 45, 4, 10, 46, 5, 10, 47, 6, 10, 47, 30, 10, 47, 56, 10, 49, 4, 10, 50, 3, 10, 51, 3,
        10, 52, 4, 10, 53, 3, 10, 54, 2, 10, 59, 2, 10, 59, 20, 10, 60, 2, 10, 60, 20, 10, 61, 2,
        10, 61, 20, 10, 62, 2, 10, 62, 20, 10, 63, 2, 10, 63, 20, 10, 64, 2, 10, 64, 20, 10, 65, 2,
        10, 65, 20, 10, 66, 2, 10, 67, 3, 10, 67, 33, 10, 68, 2, 10, 69, 2, 10, 70, 2, 10, 74, 2,
        10, 75, 12, 10, 75, 24, 10, 75, 36, 10, 76, 12, 10, 76, 23, 10, 76, 35, 10, 77, 12, 10, 77, 23,
        10, 77, 35, 10, 78, 13, 10, 78, 25, 10, 78, 37, 10, 83, 2, 10, 83, 16, 10, 84, 2, 10, 84, 16,
        10, 85, 2, 10, 89, 2, 10, 89, 16, 10, 90, 2, 10, 90, 16, 10, 91, 2, 10, 91, 16, 10, 95, 2,
        10, 96, 12, 10, 97, 12, 10, 98, 12, 10, 100, 2, 10, 104, 2, 10, 104, 16, 10, 105, 2, 10, 105, 16,
        10, 106, 2, 10, 111, 2, 10, 111, 17, 10, 112, 2, 10, 113, 3, 10, 114, 13, 10, 115, 13, 10, 116, 14,
        10, 119, 2, 10, 120, 3, 10, 121, 13, 10, 122, 13, 10, 123, 14, 10, 126, 2, 10, 127, 12, 10, 128, 12,
        10, 129, 13, 10, 136, 2, 10, 137, 2, 10, 137, 35, 10, 137, 63, 10, 138, 2, 10, 138, 31, 10, 138, 57,
        10, 139, 2, 10, 139, 33, 10, 139, 60, 10, 143, 2, 10, 143, 19, 10, 143, 40, 10, 144, 2, 10, 144, 17,
        10, 144, 36, 10, 145, 2, 10, 145, 18, 10, 145, 38, 10, 149, 2, 10, 150, 3, 10, 151, 2, 10, 155, 2,
        10, 155, 23, 10, 155, 38, 10, 156, 2, 10, 156, 16, 10, 157, 2, 10, 157, 34, 10, 158, 2, 10, 158, 18,
        10, 159, 2, 10, 160, 2, 10, 161, 3, 10, 162, 3, 10, 163, 3, 10, 163, 17, 10, 164, 3, 10, 164, 38,
        10, 165, 3, 10, 165, 25, 10, 166, 3, 10, 166, 13, 10, 167, 2, 10, 173, 2, 10, 174, 2, 10, 174, 26,
        10, 174, 44, 10, 174, 62, 10, 174, 80, 10, 176, 2, 10, 177, 2, 10, 178, 2, 10, 180, 2, 10, 181, 2,
        10, 181, 42, 10, 182, 2, 10, 182, 24, 10, 183, 2, 10, 183, 21, 10, 184, 2, 10, 185, 3, 10, 185, 24,
        10, 185, 74, 10, 188, 2, 10, 189, 2, 10, 190, 2, 10, 191, 2, 10, 192, 3, 10, 193, 3, 10, 194, 3,
        10, 196, 2, 10, 197, 2, 10, 198, 2, 10, 200, 2, 10, 201, 2, 10, 202, 3, 10, 202, 26, 10, 203, 3,
        10, 203, 22, 10, 204, 3, 10, 204, 43, 10, 205, 3, 10, 205, 25, 10, 206, 3, 10, 207, 3, 10, 208, 4,
        10, 209, 4, 10, 210, 4, 10, 211, 3, 10, 212, 3, 10, 212, 23, 10, 213, 3, 10, 214, 4, 10, 214, 25,
        10, 214, 82, 10, 216, 2, 10, 223, 2, 10, 224, 2, 10, 224, 19, 10, 225, 2, 10, 226, 2, 10, 227, 2,
        10, 228, 3, 10, 229, 3, 10, 229, 22, 10, 230, 3, 10, 232, 3, 10, 233, 3, 10, 234, 3, 10, 235, 4,
        10, 235, 26, 10, 238, 3, 10, 239, 4, 10, 240, 4, 10, 241, 5, 10, 242, 5, 10, 243, 4, 10, 244, 4,
        10, 244, 22, 10, 246, 3, 10, 247, 3, 10, 248, 3, 10, 249, 4, 10, 250, 4, 10, 251, 4, 10, 252, 4,
        10, 254, 3, 10, 254, 31, 10, 255, 3, 10, 256, 3, 10, 257, 3, 10, 257, 31, 10, 262, 2, 10, 263, 2,
        10, 263, 19, 10, 264, 2, 10, 265, 2, 10, 266, 2, 10, 267, 3, 10, 269, 3, 10, 269, 24, 10, 270, 3,
        10, 270, 23, 10, 271, 3, 10, 271, 22, 10, 272, 3, 10, 273, 3, 10, 274, 3, 10, 275, 3, 10, 276, 3,
        10, 277, 3, 10, 278, 3, 10, 280, 3, 10, 281, 3, 10, 281, 23, 10, 282, 3, 10, 282, 23, 10, 283, 3,
        10, 283, 22, 10, 283, 63, 10, 284, 3, 10, 284, 33, 10, 285, 3, 10, 286, 3, 10, 287, 3, 10, 287, 31,
        10, 293, 2, 10, 294, 2, 10, 295, 2, 10, 296, 2, 10, 297, 2, 10, 297, 23, 10, 297, 37, 10, 297, 58,
        10, 298, 2, 10, 298, 21, 10, 299, 2, 10, 299, 21, 10, 300, 2, 10, 300, 23, 10, 301, 2, 10, 302, 2,
        10, 303, 2, 10, 304, 3, 10, 305, 3, 10, 307, 2, 10, 308, 3, 10, 310, 3, 10, 319, 2, 10, 320, 3,
        10, 320, 28, 10, 321, 2, 10, 322, 2, 10, 327, 2, 10, 328, 2, 10, 329, 2, 10, 330, 2, 10, 331, 2,
        10, 332, 3, 10, 334, 3, 10, 334, 22, 10, 335, 3, 10, 335, 24, 10, 335, 52, 10, 336, 3, 10, 337, 3,
        10, 338, 3, 10, 339, 3, 10, 340, 3, 10, 341, 3, 10, 341, 26, 10, 341, 57, 10, 342, 3, 10, 342, 30,
        10, 342, 56, 10, 343, 3, 10, 343, 24, 10, 344, 3, 10, 344, 33, 10, 345, 3, 10, 346, 3, 10, 347, 3,
        10, 348, 3, 10, 349, 3, 10, 350, 3, 10, 351, 3, 10, 352, 3, 10, 353, 3, 10, 353, 31, 10, 354, 3,
        10, 355, 3, 10, 356, 4, 10, 357, 4, 10, 359, 3, 10, 360, 4, 10, 361, 4, 10, 371, 2, 10, 372, 2,
        10, 373, 2, 10, 374, 2, 10, 375, 2, 10, 376, 2, 10, 377, 3, 10, 378, 3, 10, 378, 23, 10, 378, 38,
        10, 379, 3, 10, 379, 43, 10, 380, 3, 10, 381, 3, 10, 382, 3, 10, 383, 3, 10, 384, 3, 10, 385, 3,
        10, 386, 4, 10, 387, 4, 10, 387, 43, 10, 388, 4, 10, 389, 4, 10, 390, 5, 10, 390, 24, 10, 392, 5,
        10, 392, 24, 10, 394, 4, 10, 395, 5, 10, 395, 26, 10, 395, 65, 10, 395, 104, 10, 397, 5, 10, 397, 25,
        10, 399, 4, 10, 400, 4, 10, 400, 19, 10, 400, 44, 10, 401, 4, 10, 402, 4, 10, 403, 4, 10, 404, 5,
        10, 404, 27, 10, 406, 5, 10, 406, 27, 10, 407, 5, 10, 409, 5, 10, 409, 27, 10, 410, 5, 10, 411, 5,
        10, 412, 6, 10, 412, 28, 10, 413, 6, 10, 413, 28, 10, 414, 6, 10, 414, 28, 10, 416, 6, 10, 416, 28,
        10, 419, 3, 10, 420, 3, 10, 421, 3, 10, 422, 3, 10, 422, 33, 10, 423, 3, 10, 424, 3, 10, 424, 48,
        10, 425, 3, 10, 425, 46, 10, 426, 3, 10, 427, 3, 10, 427, 30, 10, 427, 46, 10, 428, 3, 10, 428, 44,
        10, 428, 60, 10, 429, 3, 10, 429, 31, 10, 429, 47, 10, 430, 3, 10, 430, 30, 10, 430, 46, 10, 431, 3,
        10, 432, 4, 10, 433, 4, 10, 435, 3, 10, 436, 4, 10, 437, 5, 10, 438, 5, 10, 440, 4, 10, 449, 2,
        10, 450, 2, 10, 451, 2, 10, 451, 17, 10, 451, 28, 10, 451, 38, 10, 452, 2, 10, 452, 27, 10, 452, 45,
        10, 452, 64, 10, 453, 2, 10, 453, 19, 10, 453, 33, 10, 453, 48, 10, 453, 64, 10, 454, 2, 10, 455, 2,
        10, 456, 2, 10, 457, 2, 10, 458, 3, 10, 459, 3, 10, 459, 23, 10, 459, 37, 10, 459, 56, 10, 460, 3,
        10, 461, 3, 10, 462, 3, 10, 464, 3, 10, 465, 3, 10, 466, 3, 10, 468, 3, 10, 468, 31, 10, 469, 3,
        10, 469, 22, 10, 470, 3, 10, 470, 23, 10, 471, 3, 10, 473, 3, 10, 473, 29, 10, 473, 49, 10, 474, 3,
        10, 475, 3, 10, 476, 3, 10, 477, 4, 10, 478, 4, 10, 479, 4, 10, 479, 20, 10, 479, 42, 10, 480, 4,
        10, 481, 4, 10, 481, 20, 10, 481, 44, 10, 482, 4, 10, 483, 4, 10, 483, 20, 10, 484, 4, 10, 485, 4,
        10, 487, 4, 10, 488, 4, 10, 489, 5, 10, 489, 19, 10, 489, 44, 10, 490, 5, 10, 491, 5, 10, 491, 24,
        10, 492, 4, 10, 493, 4, 10, 494, 4, 10, 494, 26, 10, 495, 4, 10, 496, 5, 10, 496, 27, 10, 498, 5,
        10, 499, 5, 10, 499, 32, 10, 499, 56, 10, 500, 5, 10, 501, 5, 10, 501, 21, 10, 501, 43, 10, 503, 3,
        10, 505, 3, 10, 506, 3, 10, 507, 4, 10, 507, 25, 10, 508, 4, 10, 510, 4, 10, 510, 23, 10, 511, 4,
        10, 511, 24, 10, 512, 4, 10, 514, 3, 10, 515, 3, 10, 516, 3, 10, 517, 4, 10, 518, 4, 10, 519, 4,
        10, 521, 3, 10, 522, 3, 10, 523, 3, 10, 523, 33, 10, 524, 3, 10, 525, 3, 10, 526, 3, 10, 527, 4,
        10, 528, 4, 10, 530, 3, 10, 531, 4, 10, 532, 5, 10, 533, 5, 10, 535, 4, 10, 536, 4, 10, 537, 5,
        10, 537, 39, 10, 537, 51, 10, 538, 4, 10, 539, 5, 10, 539, 33, 10, 539, 45, 10, 541, 5, 10, 542, 5,
        10, 543, 5, 10, 544, 5, 10, 544, 40, 10, 545, 5, 10, 549, 2, 10, 550, 2, 10, 550, 19, 10, 550, 39,
        10, 550, 58, 10, 550, 78, 10, 557, 2, 10, 561, 2, 10, 561, 25, 10, 562, 2, 10, 563, 2, 10, 563, 17,
        10, 563, 29, 10, 564, 2, 10, 565, 2, 10, 566, 2, 10, 567, 3, 10, 568, 3, 10, 568, 24, 10, 569, 3,
        10, 569, 31, 10, 570, 3, 10, 571, 3, 10, 572, 3, 10, 573, 3, 10, 574, 3, 10, 575, 3, 10, 576, 3,
        10, 577, 4, 10, 578, 4, 10, 578, 20, 10, 579, 4, 10, 581, 6, 10, 582, 6, 10, 582, 22, 10, 584, 6,
        10, 585, 6, 10, 587, 6, 10, 590, 3, 10, 590, 23, 10, 591, 3, 10, 592, 4, 10, 593, 4, 10, 594, 5,
        10, 594, 26, 10, 595, 5, 10, 597, 5, 10, 599, 4, 10, 600, 4, 10, 600, 21, 10, 601, 4, 10, 602, 14,
        10, 602, 37, 10, 603, 14, 10, 603, 37, 10, 604, 14, 10, 604, 36, 10, 605, 14, 10, 606, 14, 10, 608, 4,
        10, 609, 5, 10, 611, 5, 10, 612, 5, 10, 614, 3, 10, 615, 3, 10, 616, 3, 10, 616, 31, 10, 617, 3,
        10, 617, 22, 10, 618, 3, 10, 619, 3, 10, 620, 3, 10, 620, 35, 10, 621, 3, 10, 622, 3, 10, 623, 4,
        10, 624, 4, 10, 626, 3, 10, 627, 4, 10, 628, 5, 10, 629, 5, 10, 631, 4, 10, 632, 5, 10, 633, 6,
        10, 634, 6, 10, 636, 5, 10, 640, 2, 10, 647, 2, 10, 647, 26, 10, 648, 2, 10, 649, 2, 10, 653, 2,
        10, 654, 2, 10, 655, 2, 10, 656, 2, 10, 657, 2, 10, 658, 2, 10, 659, 2, 10, 660, 2, 10, 661, 2,
        10, 662, 3, 10, 663, 3, 10, 664, 4, 10, 665, 5, 10, 665, 20, 10, 666, 5, 10, 668, 4, 10, 671, 2,
        10, 672, 2, 10, 676, 2, 10, 676, 21, 10, 677, 2, 10, 681, 2, 10, 682, 2, 10, 683, 2, 10, 684, 2,
        10, 685, 2, 10, 686, 2, 10, 687, 3, 10, 688, 3, 10, 688, 24, 10, 688, 46, 10, 688, 60, 10, 689, 3,
        10, 690, 3, 10, 691, 3, 10, 692, 3, 10, 692, 28, 10, 693, 3, 10, 694, 3, 10, 695, 3, 10, 696, 3,
        10, 697, 3, 10, 698, 4, 10, 699, 5, 10, 699, 26, 10, 701, 5, 10, 701, 27, 10, 703, 4, 10, 704, 3,
        10, 705, 3, 10, 706, 3, 10, 707, 3, 10, 708, 3, 10, 708, 47, 10, 709, 3, 10, 709, 45, 10, 710, 3,
        10, 710, 22, 10, 711, 3, 10, 711, 26, 10, 712, 3, 10, 713, 3, 10, 714, 3, 10, 714, 34, 10, 715, 3,
        10, 716, 3, 10, 717, 4, 10, 718, 4, 10, 728, 2, 10, 729, 2, 10, 729, 30, 10, 730, 2, 10, 731, 3,
        10, 732, 2, 10, 733, 2, 10, 734, 2, 10, 735, 3, 10, 736, 3, 10, 737, 4, 10, 737, 25, 10, 738, 4,
        10, 740, 4, 10, 740, 23, 10, 741, 4, 10, 741, 24, 10, 742, 4, 10, 744, 3, 10, 745, 3, 10, 746, 2,
        10, 750, 2, 10, 751, 2, 10, 751, 22, 10, 751, 66, 10, 751, 80, 10, 752, 2, 10, 752, 22, 10, 752, 54,
        10, 752, 68, 10, 753, 2, 10, 758, 2, 10, 759, 2, 10, 760, 2, 10, 761, 2, 10, 762, 2, 10, 763, 2,
        10, 764, 3, 10, 765, 3, 10, 765, 24, 10, 766, 3, 10, 766, 31, 10, 767, 3, 10, 768, 3, 10, 769, 3,
        10, 770, 3, 10, 771, 3, 10, 771, 28, 10, 771, 54, 10, 771, 81, 10, 772, 3, 10, 773, 3, 10, 774, 3,
        10, 774, 32, 10, 775, 3, 10, 776, 3, 10, 777, 4, 10, 778, 4, 10, 780, 3, 10, 781, 4, 10, 782, 4,
        10, 783, 14, 10, 784, 14, 10, 786, 6, 10, 787, 6, 10, 788, 6, 10, 790, 6, 10, 790, 43, 10, 791, 6,
        10, 799, 2, 10, 800, 2, 10, 800, 23, 10, 801, 2, 10, 801, 30, 10, 802, 2, 10, 803, 2, 10, 804, 2,
        10, 805, 2, 10, 806, 2, 10, 807, 2, 10, 808, 2, 10, 809, 2, 10, 810, 2, 10, 811, 3, 10, 812, 2,
        10, 813, 2, 10, 814, 2, 10, 815, 3, 10, 816, 3, 10, 817, 2, 10, 822, 2, 10, 823, 2, 10, 824, 2,
        10, 825, 2, 10, 826, 2, 10, 827, 2, 10, 827, 16, 10, 829, 2, 10, 830, 3, 10, 831, 3, 10, 832, 3,
        10, 833, 3, 10, 833, 19, 10, 834, 3, 10, 835, 3, 10, 836, 3, 10, 836, 50, 10, 837, 2, 10, 838, 2,
        10, 839, 2, 10, 840, 3, 10, 841, 4, 10, 841, 19, 10, 842, 4, 10, 844, 3, 10, 845, 4, 10, 846, 4,
        10, 847, 4, 10, 848, 5, 10, 848, 20, 10, 849, 5, 10, 851, 4, 10, 852, 5, 10, 852, 20, 10, 853, 5,
        10, 856, 3, 10, 857, 3, 10, 858, 3, 10, 859, 3, 10, 859, 19, 10, 860, 3, 10, 861, 2, 10, 863, 2,
        10, 864, 3, 10, 865, 4, 10, 865, 22, 10, 866, 4, 10, 867, 4, 10, 867, 20, 10, 868, 4, 10, 869, 3,
        10, 871, 2, 10, 872, 2, 10, 873, 3, 10, 874, 3, 10, 875, 3, 10, 876, 3, 10, 877, 4, 10, 878, 4,
        10, 879, 4, 10, 880, 4, 10, 883, 3, 10, 885, 2, 10, 886, 2, 10, 887, 2, 10, 892, 2, 10, 893, 2,
        10, 894, 3, 10, 895, 3, 10, 895, 17, 10, 896, 3, 10, 897, 4, 10, 897, 29, 10, 898, 4, 10, 901, 2,
        10, 906, 2, 10, 907, 2, 10, 908, 2, 10, 909, 2, 10, 910, 2, 10, 911, 2, 10, 912, 2, 10, 912, 34,
        10, 913, 2, 10, 913, 51, 10, 914, 2, 10, 914, 35, 10, 915, 2, 10, 915, 47, 10, 916, 2, 10, 916, 26,
        10, 917, 2, 10, 922, 2, 10, 923, 2, 10, 923, 27, 10, 924, 2, 10, 925, 2, 10, 926, 2, 10, 927, 2,
        10, 928, 2, 10, 929, 3, 10, 930, 3, 10, 930, 24, 10, 931, 3, 10, 931, 31, 10, 932, 3, 10, 933, 3,
        10, 934, 3, 10, 935, 3, 10, 936, 3, 10, 937, 3, 10, 938, 3, 10, 939, 3, 10, 940, 3, 10, 941, 3,
        10, 942, 3, 10, 943, 3, 10, 944, 3, 10, 945, 3, 10, 946, 3, 10, 947, 3, 10, 948, 3, 10, 949, 4,
        10, 950, 4, 10, 953, 3, 10, 954, 3, 10, 955, 3, 10, 955, 24, 10, 956, 3, 10, 957, 3, 10, 958, 3,
        10, 959, 3, 10, 959, 28, 10, 959, 65, 10, 960, 3, 10, 960, 20, 10, 960, 55, 10, 961, 3, 10, 962, 4,
        10, 962, 36, 10, 963, 4, 10, 963, 37, 10, 964, 4, 10, 964, 35, 10, 966, 3, 10, 967, 3, 10, 968, 3,
        10, 968, 39, 10, 969, 3, 10, 970, 3, 10, 971, 4, 10, 972, 4, 10, 974, 3, 10, 975, 4, 10, 976, 4,
        10, 976, 21, 10, 977, 4, 10, 978, 25, 10, 979, 20, 10, 981, 6, 10, 982, 6, 10, 983, 6, 10, 984, 19,
        10, 992, 2, 10, 993, 2, 10, 994, 2, 10, 995, 2, 10, 996, 2, 10, 997, 2, 10, 998, 3, 10, 999, 3,
        10, 999, 24, 10, 1000, 3, 10, 1000, 31, 10, 1001, 3, 10, 1002, 3, 10, 1003, 3, 10, 1004, 3, 10, 1005, 3,
        10, 1006, 3, 10, 1007, 3, 10, 1008, 3, 10, 1009, 3, 10, 1010, 3, 10, 1011, 3, 10, 1011, 27, 10, 1011, 52,
        10, 1012, 3, 10, 1013, 3, 10, 1014, 3, 10, 1014, 37, 10, 1015, 3, 10, 1016, 3, 10, 1017, 4, 10, 1018, 4,
        10, 1020, 3, 10, 1021, 4, 10, 1022, 4, 10, 1023, 14, 10, 1025, 6, 10, 1026, 6, 10, 1027, 6, 10, 1028, 14,
        10, 1038, 2, 10, 1039, 2, 10, 1040, 2, 10, 1040, 18, 10, 1040, 30, 10, 1041, 2, 10, 1042, 3, 10, 1042, 28,
        10, 1043, 3, 10, 1043, 28, 10, 1044, 3, 10, 1044, 28, 10, 1045, 2, 10, 1046, 2, 10, 1047, 2, 10, 1048, 2,
        10, 1048, 19, 10, 1049, 2, 10, 1050, 2, 10, 1051, 2, 10, 1052, 3, 10, 1054, 3, 10, 1055, 3, 10, 1056, 3,
        10, 1056, 25, 10, 1057, 3, 10, 1057, 23, 10, 1058, 3, 10, 1059, 3, 10, 1059, 22, 10, 1060, 3, 10, 1060, 22,
        10, 1062, 3, 10, 1062, 24, 10, 1063, 3, 10, 1064, 3, 10, 1065, 3, 10, 1066, 3, 10, 1067, 3, 10, 1068, 3,
        10, 1069, 3, 10, 1070, 3, 10, 1071, 3, 10, 1072, 3, 10, 1073, 3, 10, 1074, 3, 10, 1075, 3, 10, 1076, 3,
        10, 1078, 3, 10, 1079, 3, 10, 1080, 3, 10, 1081, 3, 10, 1082, 3, 10, 1082, 33, 10, 1083, 3, 10, 1084, 3,
        10, 1085, 3, 10, 1085, 20, 10, 1087, 2, 0, 67, 2, 0, 68, 2, 0, 68, 18, 0, 69, 2, 0, 73, 2,
        0, 74, 2, 0, 75, 3, 0, 75, 23, 0, 75, 37, 0, 76, 3, 0, 77, 2, 0, 78, 2, 0, 79, 2,
        0, 83, 2, 0, 84, 2, 0, 85, 2, 0, 86, 3, 0, 87, 3, 0, 87, 18, 0, 88, 3, 0, 89, 22,
        0, 90, 19, 0, 91, 19, 0, 92, 20, 0, 93, 19, 0, 95, 5, 0, 95, 38, 0, 96, 5, 0, 96, 52,
        0, 98, 3, 0, 100, 2, 0, 101, 3, 0, 102, 3, 0, 102, 34, 0, 110, 2, 0, 111, 2, 0, 112, 2,
        0, 113, 2, 0, 114, 2, 0, 116, 2, 0, 117, 2, 0, 118, 2, 0, 119, 3, 0, 120, 2, 0, 121, 2,
        0, 122, 2, 0, 122, 17, 0, 123, 2, 0, 124, 2, 0, 125, 2, 0, 127, 2, 0, 127, 14, 0, 128, 2,
        0, 128, 23, 0, 128, 42, 0, 129, 2, 0, 130, 2, 0, 131, 3, 0, 131, 28, 0, 132, 2, 0, 133, 2,
        0, 134, 3, 0, 136, 3, 0, 138, 3, 0, 138, 25, 0, 140, 2, 0, 144, 2, 0, 144, 17, 0, 144, 33,
        0, 145, 2, 0, 146, 2, 0, 147, 2, 0, 148, 3, 0, 149, 2, 0, 150, 2, 0, 151, 2, 0, 152, 2,
        0, 153, 2, 0, 153, 20, 0, 153, 34, 0, 154, 2, 0, 155, 2, 0, 156, 3, 0, 157, 3, 0, 158, 3,
        0, 159, 3, 0, 160, 4, 0, 160, 19, 0, 161, 4, 0, 161, 23, 0, 162, 4, 0, 163, 4, 0, 165, 3,
        0, 165, 51, 0, 167, 2, 0, 168, 2, 0, 169, 2, 0, 170, 3, 0, 171, 4, 0, 172, 4, 0, 173, 4,
        0, 175, 3, 0, 175, 32, 0, 177, 2, 0, 178, 3, 0, 179, 3, 0, 180, 3, 0, 181, 3, 0, 183, 3,
        0, 184, 3, 0, 186, 2, 0, 187, 2,
    };
}
