#define ACCURATE_SEEK

using UnityEngine;
#if ENABLE_INPUT_SYSTEM 
using UnityEngine.InputSystem;
#endif
using UnityEngine.UI;

using UnityEngine.Animations.Rigging;
using System;
using System.Collections.Generic;
using System.Collections;
using Unity​Engine.Rendering;
/* Note: animations are called via the controller for both the character and capsule using animator null checks
 */

using StarterAssets;
using System.Linq;
using static UIController_Overlay;
using static UnityEditor.PlayerSettings;
using UnityEngine.XR;
using UnityEditor.Experimental.GraphView;



[RequireComponent(typeof(CharacterController))]
public class RobotController : Pausable
{





    [Header("Player Grounded")]
    [Tooltip("If the character is grounded or not. Not part of the CharacterController built in grounded check")]
    public bool Grounded = true;

    [Tooltip("Useful for rough ground")]
    public float GroundedOffset = -0.14f;

    [Tooltip("The radius of the grounded check. Should match the radius of the CharacterController")]
    public float GroundedRadius = 0.28f;

    [Tooltip("What layers the character uses as ground")]
    public LayerMask GroundLayers;

    [Header("Cinemachine")]
    [Tooltip("The follow target set in the Cinemachine Virtual Camera that the camera will follow")]
    public GameObject CinemachineCameraTarget;

    // 上がマイナスなので注意
    [Tooltip("How far in degrees can you move the camera up")]
    public float TopClamp = -30.0f;

    [Tooltip("How far in degrees can you move the camera down")]
    public float BottomClamp = 60.0f;

    [Tooltip("Additional degress to override the camera. Useful for fine tuning camera position when locked")]
    public float CameraAngleOverride = 0.0f;

    [Tooltip("For locking the camera position on all axis")]
    public bool LockCameraPosition = false;

    //振りかぶり中の旋回。2段目以降のスカり防止のためなので、遅めに
    [SerializeField] float RotateSpeed_BeforeSlash = 3.0f;

    //ジャンプ格闘の上下方向は固定にしたいのでここで持つ。
    [SerializeField] float InitialVerticalSpeed_JumpSlash = 60.0f;

    //連ザ格闘の上下角度限界。
    [SerializeField] float seedSlash_PitchLimit = 30.0f;

    const float voidshift_limit_distance = 20.0f;
    const float voidshift_speed = 120.0f;


    public Vector3 cameraPosition;
    public Quaternion cameraRotation;
    int prev_cam_type = -1;
    const float cameraPosition_smooth = 0.3f;
    const float cameraRotation_smooth = 0.3f;
    public int _HP = 500;
    public bool invulnerable = false;

    [SerializeField] GameObject shieldeffect;

    public int HP
    {
        get { return _HP; }
        set
        {
            if (value != _HP)
            {

                _HP = value;

                if (is_player)
                {
                    HPSlider.value = _HP;
                    HPText.text = $"{_HP}/{robotParameter.MaxHP}";
                }


            }
        }
    }




    int stepremain = 0;
    int nextdrive_free_boost = 0;

    public bool is_player;

    static public Vector3 offset = new Vector3(0.0f, 8.0f, -15.0f);

    public Vector3 slash_camera_offset;
    public bool slash_camera_offset_set = false;

    // cinemachine
    public float _cinemachineTargetYaw;
    public float _cinemachineTargetPitch;

    // player
    private float _speed;
    private float _animationBlend;
    private float _targetRotation = 0.0f;
    private float _rotationVelocity;
    public float _verticalVelocity;


    // animation IDs
    private int _animIDVerticalSpeed;
    private int _animIDGround;
    private int _animIDStand;
    private int _animIDWalk;
    private int _animIDJump;
    private int _animIDAir;

    private int _animIDStep_Left;
    private int _animIDStep_Right;
    private int _animIDStep_Front;
    private int _animIDStep_Back;

    private int _animIDDash;

    private int _animIDKnockback_Back;
    private int _animIDKnockback_Front;
    private int _animIDKnockback_Left;
    private int _animIDKnockback_Right;

    private int _animIDKnockback_Strong_Back;
    private int _animIDKnockback_Strong_Front;
    private int _animIDKnockback_Strong_Left;
    private int _animIDKnockback_Strong_Right;

    private int _animIDDown;
    private int _animIDGetup;

    private int _animIDStand2;
    private int _animIDStand3;
    private int _animIDStand4;
    private int _animIDStand5;

    private int _animIDRollingFire_Left;
    private int _animIDRollingFire_Right;
    private int _animIDRollingFire2_Left;
    private int _animIDRollingFire2_Right;
    private int _animIDRollingFire3_Left;
    private int _animIDRollingFire3_Right;
    private int _animIDRollingFire4_Left;
    private int _animIDRollingFire4_Right;
    private int _animIDRollingFire5_Left;
    private int _animIDRollingFire5_Right;

    private int _animIDSnipeFire;
    private int _animIDSnipeFire2;
    private int _animIDSnipeFire3;
    private int _animIDSnipeFire4;

    private int _animIDSweep_Left;
    private int _animIDSweep_Right;

    int ChooseDualwieldStandMotion()
    {
        if (Sword != null && Sword.twohanded)
            return _animIDStand4;
        if (carrying_weapon)
            return _animIDStand3;
        if (gatling)
            return _animIDStand5;

        if (rightWeapon != null && rightWeapon.dualwielded)
            return _animIDStand;
        else
            return _animIDStand2;
    }

    private int _animIDSubFire;

    private int _animIDHeavyFire;

    public int slash_count = 0;
    bool combo_reserved = false;
    public int slash_followthrough = -1;

    enum ComboType
    {
        SLASH,
        SHOOT,
        ROLLINGSLASH,
        DASHSLASH
    }

    ComboType comboType;

    bool jumpslash_end_forward = false;

    bool jumpslash_as_lowerslash = false;

    /*   const int GroundSlash_Num = 3;
       private int[] _animIDGroundSlash;

       const int AirSlash_Num = 1;
       private int[] _animIDAirSlash = new int[AirSlash_Num];

       const int LowerSlash_Num = 1;
       private int[] _animIDLowerSlash = new int[LowerSlash_Num];*/





    Vector3 dashslash_offset;

    int hitslow_timer = 0;
    int hitstop_timer = 0;
    float intend_animator_speed = 1.0f;

    int knockback_accum = 0;
    int knockback_accum_reset_timer = 0;

    private Animator _animator;
    [SerializeField] private CharacterController _controller;
    private Vector3 hitNormal;

    private float org_controller_height;
    private float min_controller_height;

    private const float _threshold = 0.01f;

    private bool _hasAnimator;

    public InputBase _input = null; // プレイヤーの場合、WorldManagerから設定される
    bool prev_slash = false;
    bool prev_sprint = false;
    bool prev_fire = false;
    bool prev_lockswitch = false;

    bool _burst = false;

    bool burst
    {
        get { return _burst; }

        set
        {
            if (_burst != value)
            {
                _burst = value;

                if (is_player)
                {
                    uIController_Overlay.ringMenu.SetActive(_burst);
                }
            }
        }
    }



    public MultiAimConstraint headmultiAimConstraint;
    public MultiAimConstraint chestmultiAimConstraint;
    public MultiAimConstraint rhandmultiAimConstraint;
    public MultiAimConstraint lhandmultiAimConstraint;
    public RigBuilder rigBuilder;

    //public MultiAimConstraint rarmmultiAimConstraint;
    public OverrideTransform overrideTransform;
    public GameObject aimingBase;
    public GameObject shoulder_hint;
    public GameObject chest_hint;

    public GameObject aiming_hint
    {
        get
        {
            if (twohanded) return chest_hint;
            else return shoulder_hint;
        }
    }

    public GameObject Head = null;
    public GameObject Chest = null;
    public GameObject RHand = null;
    public GameObject LHand = null;
    public GameObject LShoulder = null;

    public GameObject[] chestWeapon_anchor;

    //public bool dualwielding
    //{
    //    get { return rightWeapon.heavy || rightWeapon.dualwielded; }
    //}

    public bool twohanded
    {
        get
        {
            bool rightWeapon_heavy = rightWeapon == null ? false : rightWeapon.heavy;
            bool Sword_twohanded = Sword == null ? false : Sword.twohanded;
            bool dualwielding = rightWeapon == null ? false : rightWeapon.dualwielded;
            bool twohanded = rightWeapon == null ? false : rightWeapon.twohanded;

            return rightWeapon_heavy || robotParameter.dualwield_lightweapon || Sword_twohanded || carrying_weapon || gatling || dualwielding || twohanded;
        }
    }

    public bool carrying_weapon
    {
        get
        {
            if (rightWeapon != null)
                return rightWeapon.carrying;
            else
                return false;
        }
    }

    public bool gatling
    {
        get
        {
            if (rightWeapon != null)
                return rightWeapon.gatling;
            else
                return false;
        }
    }

    public bool step_boost = false;
    public enum LockonState
    {
        FREE,
        SEEKING,
        LOCKON
    }

    [SerializeField]
    List<Thruster> thrusters = new List<Thruster>();

    LockonState lockonState = LockonState.FREE;


#if ACCURATE_SEEK
    float initial_lockon_angle = 90.0f;
    int seek_time = 0;
    int seek_time_max = 20;
#endif
    public RobotController Target_Robot;

    public bool lockonmode = false;

    //private GameObject target_chest;
    private GameObject target_head;

    public List<RobotController> lockingEnemys = new List<RobotController>(); // 自分をロックオンしてる敵

    private float _headaimweight = 0.0f;

    private float _chestaimweight = 0.0f;

    private float _rarmaimweight = 0.0f;

    public Vector3 virtual_targeting_position_forBody;
    public Vector3 virtual_targeting_position_forUI;

    public bool fire_done = false;
    public int fire_followthrough = 0;
    public bool rollingfire_followthrough = false;
    public bool quickdraw_followthrough = false;

    private float _barmlayerweight = 0.0f;

    private int death_timer = 0;
    private int death_timer_max = 30;

    private bool nextdrive = false;

    RobotController finish_dealer;
    Vector3 finish_dir;

    [NonSerialized] public float firing_multiplier = 1.0f;

    float lockon_multiplier
    {
        get
        {
            if (rightWeapon != null)
                return rightWeapon.lockon_multiplier;
            else
                return 1.0f;
        }
    }

    public Animator animator;

    public GameObject explode_prefab;

    public GameObject stompHitEffect_prefab;

    SkinnedMeshRenderer skinnedMeshRenderer;

    Material[] material_org;
    Material[] material_in_voidshift;

    public WorldManager.Team team;

    public WorldManager.ArmyInstance.Group groupInst = null;

    //public bool firing = false;

    bool event_grounded = false;
    bool event_jumped = false;
    bool event_stepped = false;
    bool event_stepbegin = false;
    bool event_dashed = false;
    bool event_knockbacked = false;
    bool event_getup = false;
    bool event_downed = false;
    bool event_slash = false;
    bool event_fired = false;
    bool event_rollingfired = false;
    bool event_subfired = false;
    bool event_heavyfired = false;
    bool event_swing = false;
    public bool event_acceptnextslash = false;

    bool backblast_processed = false;

    public enum UpperBodyState
    {
        STAND,
        FIRE,
        KNOCKBACK,
        DOWN,
        GETUP,
        SLASH,
        SLASH_DASH,
        SUBFIRE,
        HEAVYFIRE,
        JumpSlash,
        JumpSlash_Jump,
        JumpSlash_Ground,
        ROLLINGFIRE,
        ROLLINGHEAVYFIRE,
        STEADYFIRE,
        STEADYHEAVYFIRE,
        VOIDSHIFT,
        SWEEP
    }

    public enum LowerBodyState
    {
        STAND,
        WALK,
        FIRE,
        AIR,
        GROUND,
        JUMP,
        AIRFIRE,
        STEP,
        STEPGROUND,
        DASH,
        AIRROTATE,
        KNOCKBACK,
        DOWN,
        GETUP,
        SLASH,
        SLASH_DASH,
        SUBFIRE,
        AIRSUBFIRE,
        HEAVYFIRE,
        AIRHEAVYFIRE,
        JumpSlash,
        JumpSlash_Jump,
        JumpSlash_Ground,
        ROLLINGFIRE,
        AIRROLLINGFIRE,
        ROLLINGHEAVYFIRE,
        AIRROLLINGHEAVYFIRE,
        STEADYFIRE,
        AIRSTEADYFIRE,
        STEADYHEAVYFIRE,
        AIRSTEADYHEAVYFIRE,
        GROUND_FIRE,
        GROUND_SUBFIRE,
        GROUND_HEAVYFIRE,
        VOIDSHIFT,
        SWEEP
    }

    public enum SubState_Slash
    {
        GroundSlash,
        AirSlash,
        LowerSlash,
        QuickSlash,
        DashSlash,
        AirSlashSeed,
        SlideSlashSeed,
        RollingSlash,
        JumpSlash, //SlashMotionInfoの定義用
        JumpSlash_Jump, //SlashMotionInfoの定義用
        JumpSlash_Ground, //SlashMotionInfoの定義用
    }

    public enum SubState_SlashType
    {
        GROUND,
        AIR
    }

    public Dictionary<SubState_Slash, SubState_SlashType> dicSubStateSlashType = new Dictionary<SubState_Slash, SubState_SlashType>
    {
        {SubState_Slash.GroundSlash,SubState_SlashType.GROUND},
        {SubState_Slash.AirSlash,SubState_SlashType.AIR},
        {SubState_Slash.LowerSlash,SubState_SlashType.GROUND},
        {SubState_Slash.QuickSlash,SubState_SlashType.GROUND},
        {SubState_Slash.DashSlash,SubState_SlashType.AIR},
        {SubState_Slash.AirSlashSeed,SubState_SlashType.AIR },
        {SubState_Slash.SlideSlashSeed,SubState_SlashType.AIR },
        {SubState_Slash.RollingSlash,SubState_SlashType.GROUND }
    };

    public SubState_Slash subState_Slash;

    public enum StepDirection
    {
        FORWARD, LEFT, BACKWARD, RIGHT,
        FORWARD_LEFT, FORWARD_RIGHT,
        BACKWARD_LEFT, BACKWARD_RIGHT,
    }

    public enum StepMotion
    {
        FORWARD, LEFT, BACKWARD, RIGHT
    }

    public StepDirection stepDirection; //AIから参照するので
    StepMotion stepMotion;
    bool ground_boost_now = false;
    bool extreme_slide_now = false;
    public UpperBodyState upperBodyState = RobotController.UpperBodyState.STAND;
    public LowerBodyState lowerBodyState = RobotController.LowerBodyState.STAND;

    KnockBackType_Taken knockBackType_Taken;

    float steptargetrotation;

    public GameObject HUDCanvas;
    Slider boostSlider;
    Slider HPSlider;
    TMPro.TextMeshProUGUI HPText;
    Image alertImage_forward;
    Image alertImage_back;
    Image alertImage_left;
    Image alertImage_right;

    Image dangerImage_forward;
    Image dangerImage_back;
    Image dangerImage_left;
    Image dangerImage_right;

  

  
    //bool ringMenu_Center_LMB_available;
    //bool ringMenu_Center_RMB_available;
    bool ringMenu_Up_LMB_available;
    bool ringMenu_Up_RMB_available;
    bool ringMenu_Down_LMB_available;
    bool ringMenu_Down_RMB_available;
    bool ringMenu_Left_LMB_available;
    bool ringMenu_Left_RMB_available;
    bool ringMenu_Right_LMB_available;
    bool ringMenu_Right_RMB_available;

    public enum RingMenuDir
    {
        Center, Left, Up, Right, Down
    }

    RingMenuDir ringMenuDir = RingMenuDir.Center;

    enum RingMenuState
    {
        Close, Shoot, Slash
    }

    RingMenuState ringMenuState = RingMenuState.Close;

    bool fire_dispatch;
    int fire_dispatch_triggerhold_max = 10;
    int fire_dispatch_triggerhold = 0;
    bool slash_dispatch;

    Vector2 ringMenuAccum = Vector2.zero;
    public GameObject damageText_prefab;
    public GameObject damageText_player_prefab;

    Vector3 knockbackdir;
    bool speed_overrideby_knockback = false;



    [SerializeField] int _boost;

    public bool dead = false;

    public int boost
    {
        get { return _boost; }
        set
        {
            _boost = value;

            if (is_player)
                boostSlider.value = _boost;
        }
    }

    int boost_regen_time = 0;

    int shoot_skill_energy;
    int slash_skill_energy;

    int shoot_skill_energy_max;
    int slash_skill_energy_max;

    int shoot_skill_Reload_Time;
    int slash_skill_Reload_Time;

    GameObject shoot_skill_PanelItemObj = null;
    [SerializeField] GameObject shoot_skill_PanelItem_prefab = null;
    WeaponPanelItem shoot_skill_PanelItem = null;

    GameObject slash_skill_PanelItemObj = null;
    [SerializeField] GameObject slash_skill_PanelItem_prefab = null;
    WeaponPanelItem slash_skill_PanelItem = null;

    public GameObject Rhand;

    public Weapon rightWeapon;

    public Weapon shoulderWeapon;

    public InfightWeapon Sword;

    public UIController_Overlay uIController_Overlay;

    private bool spawn_completed = false; // スポーンしたフレームにTakeDamage呼ばれると落ちるので

    public GameObject AimHelper_Head = null;
    public GameObject AimHelper_Chest = null;
    public GameObject AimHelper_RHand = null;
    public GameObject AimHelper_LHand = null;

    Quaternion AimTargetRotation_Head;
    Quaternion AimTargetRotation_Chest;

    public enum KnockBackType_Deal
    {
        None,
        Normal,
        Down,
        Finish,
        KnockUp,
        Weak_MachineGun,
        Aerial,
        Weak_MachineGun_Modern,
        Weak_ShotGun
    }
    public enum KnockBackType_Taken
    {
        None,
        Normal,
        Aerial
    }

    [Flags]
    public enum ItemFlag
    {
        NextDrive = 1 << 0,
        ExtremeSlide = 1 << 1,
        GroundBoost = 1 << 2,
        SkilledLanding = 1 << 3,
        AgileBooster = 1 << 4,
        Hovercraft = 1 << 5,
        FlightUnit = 1 << 6,
        RollingShoot = 1 << 7,
        DashSlash = 1 << 8,
        ChainFire = 1 << 9,
        IaiSlash = 1 << 10,
        JumpSlash = 1 << 11,
        SteadyShoot = 1 << 12,
        QuickDraw = 1 << 13,
        RunningTakeOff = 1 << 14,
        CounterMeasure = 1 << 15,
        WaveRide = 1 << 16,
        TrackingSystem = 1 << 17,
        MirageCloud = 1 << 18,
        InfightBoost = 1 << 19,
        MassIllusion = 1 << 20,
        SeedOfArts = 1 << 21,
        SpinningSlash = 1 << 22,
        RapidStream = 1 << 23,
        HorizonSweep = 1 << 24,
        AssaultArmor = 1 << 25
    }



    public AudioSource audioSource;
    public AudioSource audioSource_Boost;

    [SerializeField] AudioClip audioClip_Walk;
    [SerializeField] AudioClip audioClip_Ground;
    [SerializeField] AudioClip audioClip_Step;
    [SerializeField] AudioClip audioClip_Swing;

    public bool has_hitbox
    {
        get
        {
            return spawn_completed && !dead;
        }
    }

    public void TakeDamage(Vector3 pos, Vector3 dir, int damage, KnockBackType_Deal knockBackType, RobotController dealer)
    {
        /*if (!spawn_completed)
            return;

        if (dead)
            return;

        if (lowerBodyState == LowerBodyState.VOIDSHIFT)
            return;*/

        if (invulnerable)
        {
            DoHitStop(2);
            return;
        }

        if (knockBackType == KnockBackType_Deal.Weak_MachineGun || knockBackType == KnockBackType_Deal.Weak_MachineGun_Modern || knockBackType == KnockBackType_Deal.Weak_ShotGun)
        {
            if(knockBackType == KnockBackType_Deal.Weak_MachineGun_Modern)
                DoHitStop(2);

            if ( (lowerBodyState != LowerBodyState.DOWN && lowerBodyState != LowerBodyState.KNOCKBACK) || knockBackType == KnockBackType_Deal.Weak_ShotGun)
            {
                knockback_accum += 35;
                knockback_accum_reset_timer = 60;
            }

            if (knockback_accum < 100)
                knockBackType = KnockBackType_Deal.None;
            else
            {
                knockBackType = KnockBackType_Deal.Normal;
                knockback_accum = 0;
            }
        }

        _input.OnTakeDamage(pos, dir, damage, knockBackType, dealer);

        HP = Math.Max(0, HP - damage);

        if (is_player || (dealer && dealer.is_player))
        {
            GameObject damageText_obj = GameObject.Instantiate(is_player ? damageText_player_prefab : damageText_prefab, HUDCanvas.transform);
            RectTransform rectTransform = damageText_obj.GetComponent<RectTransform>();
            DamageText damageText = damageText_obj.GetComponent<DamageText>();

            damageText.Position = pos;
            damageText.rectTransform = rectTransform;
            damageText.canvasTransform = HUDCanvas.GetComponent<RectTransform>();
            damageText.uiCamera = uIController_Overlay.uiCamera;
            damageText.from_player = (dealer && dealer.is_player);
            damageText.damage = damage;
            //damageText.worldManager = worldManager;
        }

        if (HP <= 0 && robotParameter.MaxHP > 0)
        {
            dead = true;
            death_timer = death_timer_max;
            finish_dealer = dealer;
            finish_dir = dir;
        }

        

        //将来的にはDoDamageを作ってそっちで処理
        if (dealer && dealer.is_player)
            WorldManager.current_instance.player_dealeddamage += damage;

        if (knockBackType != KnockBackType_Deal.None || dead)
        {
            //if (lowerBodyState != LowerBodyState.DOWN || !Grounded)
            {
                if ((!Grounded && knockBackType!=KnockBackType_Deal.Aerial) || knockBackType == KnockBackType_Deal.Down || knockBackType == KnockBackType_Deal.KnockUp)
                {


                    if (knockBackType == KnockBackType_Deal.KnockUp && lowerBodyState != LowerBodyState.DOWN)
                    {
                        knockbackdir = Vector3.zero;
                        knockbackdir.y = 1.0f;
                        _speed = 0.0f;
                        _verticalVelocity = robotParameter.KnockbackSpeed*1.0f;
                    }
                    else
                    {
                        knockbackdir = dir;
                        knockbackdir.y = 0.0f;


                        if (knockBackType == KnockBackType_Deal.Finish)
                        {
                            _speed = robotParameter.KnockbackSpeed;
                            _verticalVelocity = 0;
                        }
                        else
                        {
                            _speed = robotParameter.KnockbackSpeed / 2;
                            _verticalVelocity = 0.0f;
                        }
                    }

                    TransitLowerBodyState(LowerBodyState.DOWN);

                    intend_animator_speed = 1.0f;
                }
                else
                {
                    event_knockbacked = false;



                    upperBodyState = UpperBodyState.KNOCKBACK;
                    lowerBodyState = LowerBodyState.KNOCKBACK;

                    knockbackdir = dir;
                    knockbackdir.y = 0.0f;

                    float knockbackdegree = Mathf.Atan2(knockbackdir.x, knockbackdir.z) * Mathf.Rad2Deg;

                    float stepmotiondegree = Mathf.Repeat(knockbackdegree - transform.eulerAngles.y + 180.0f, 360.0f) - 180.0f;

                    if (dead)
                    {
                        if (stepmotiondegree >= 45.0f && stepmotiondegree < 135.0f)
                            _animator.Play(_animIDKnockback_Strong_Right, 0, 0);
                        else if (stepmotiondegree >= 135.0f || stepmotiondegree < -135.0f)
                            _animator.Play(_animIDKnockback_Strong_Back, 0, 0);
                        else if (stepmotiondegree >= -135.0f && stepmotiondegree < -45.0f)
                            _animator.Play(_animIDKnockback_Strong_Left, 0, 0);
                        else
                            _animator.Play(_animIDKnockback_Strong_Front, 0, 0);

                        _speed = robotParameter.KnockbackSpeed * 4;

                        intend_animator_speed = 1.0f;
                    }
                    else if (knockBackType == KnockBackType_Deal.Finish)
                    {
                        if (stepmotiondegree >= 45.0f && stepmotiondegree < 135.0f)
                            _animator.Play(_animIDKnockback_Strong_Right, 0, 0);
                        else if (stepmotiondegree >= 135.0f || stepmotiondegree < -135.0f)
                            _animator.Play(_animIDKnockback_Strong_Back, 0, 0);
                        else if (stepmotiondegree >= -135.0f && stepmotiondegree < -45.0f)
                            _animator.Play(_animIDKnockback_Strong_Left, 0, 0);
                        else
                            _animator.Play(_animIDKnockback_Strong_Front, 0, 0);

                        _speed = robotParameter.KnockbackSpeed * 4;

                        //intend_animator_speed = 4.0f;
                        intend_animator_speed = 2.0f; // 強ノックバック用のステートはフレーム数が2倍にしてあるのを合わせるため

                    }
                    // マシンガンのよろけは蓄積式にしたので使われていない
                    //else if (knockBackType == KnockBackType.Weak)
                    //{
                    //    if (stepmotiondegree >= 45.0f && stepmotiondegree < 135.0f)
                    //        _animator.Play(_animIDKnockback_Strong_Right, 0, 0);
                    //    else if (stepmotiondegree >= 135.0f || stepmotiondegree < -135.0f)
                    //        _animator.Play(_animIDKnockback_Strong_Back, 0, 0);
                    //    else if (stepmotiondegree >= -135.0f && stepmotiondegree < -45.0f)
                    //        _animator.Play(_animIDKnockback_Strong_Left, 0, 0);
                    //    else
                    //        _animator.Play(_animIDKnockback_Strong_Front, 0, 0);
                    //    _speed = robotParameter.KnockbackSpeed;
                    //    intend_animator_speed = 4.0f;
                    //}
                    else //if (knockBackType == KnockBackType.Normal)
                    {

                        if (stepmotiondegree >= 45.0f && stepmotiondegree < 135.0f)
                            _animator.Play(_animIDKnockback_Right, 0, 0);
                        else if (stepmotiondegree >= 135.0f || stepmotiondegree < -135.0f)
                            _animator.Play(_animIDKnockback_Back, 0, 0);
                        else if (stepmotiondegree >= -135.0f && stepmotiondegree < -45.0f)
                            _animator.Play(_animIDKnockback_Left, 0, 0);
                        else
                            _animator.Play(_animIDKnockback_Front, 0, 0);

                        _speed = robotParameter.KnockbackSpeed * 2;

                        intend_animator_speed = 1.0f;
                    }

                    _controller.height = 7.0f;

                    _verticalVelocity = 0.0f;

                    speed_overrideby_knockback = true;
                }

                if (Sword != null)
                    Sword.emitting = false;

                // 射撃中だった場合に備えて
                if (twohanded)
                {
                    _animator.CrossFadeInFixedTime(ChooseDualwieldStandMotion(), 0.5f, 2);
                }
            }

            knockBackType_Taken = knockBackType == KnockBackType_Deal.Aerial ? KnockBackType_Taken.Aerial : KnockBackType_Taken.Normal;

            if (rightWeapon != null)
                rightWeapon.OnKnockback();
            if (shoulderWeapon != null)
                shoulderWeapon.OnKnockback();

            if(mirage_time > 0)
            {
                prev_virtual_targeted_position = virtual_targeted_position = GetCenter();
            }

            StopMirage();
            
            transform.rotation = Quaternion.Euler(0.0f, transform.eulerAngles.y, 0.0f);
        }


    }

    private void TargetEnemy(RobotController robotController)
    {
        UntargetEnemy();

        Target_Robot = robotController;

        //target_chest = Target_Robot.Chest;
        target_head = Target_Robot.Head;

        //rigBuilder.Build();

        Target_Robot.lockingEnemys.Add(this);

        if (is_player)
            uIController_Overlay.target = Target_Robot;
    }

    public void UntargetEnemy()
    {
        if (Target_Robot != null)
        {
            Target_Robot.lockingEnemys.Remove(this);
            lockonmode = false;
        }
    }

    public void PurgeTarget(RobotController robotController)
    {
        Target_Robot = null;
        lockonmode = false;

        //target_chest = null;
        target_head = null;

        //rigBuilder.Build();

        if (is_player)
            uIController_Overlay.target = null;
    }

    private void Awake()
    {
        ArmWeapon();

        skinnedMeshRenderer = GetComponentInChildren<SkinnedMeshRenderer>();

        material_org = skinnedMeshRenderer.materials;

        material_in_voidshift = new Material[skinnedMeshRenderer.materials.Length];

        for (int j = 0; j < material_in_voidshift.Length; j++)
        {
            Material material = new Material(material_org[j]);

            material.SetFloat("_Surface", 1);

            material.SetOverrideTag("RenderType", "Transparent");

            material.renderQueue = (int)RenderQueue.Transparent;

            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);

            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);

            material.SetInt("_ZWrite", 0);

            material.DisableKeyword("_ALPHATEST_ON");

            material.EnableKeyword("_ALPHABLEND_ON");

            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");

            var color = material.color;

            color.a = 0.1f;

            material.color = color;

            material_in_voidshift[j] = material;
        }

        WorldManager.current_instance.pausables.Add(this);


    }

    private void Start()
    {



        if (CinemachineCameraTarget != null)
        {
            _cinemachineTargetYaw = CinemachineCameraTarget.transform.rotation.eulerAngles.y;
            _cinemachineTargetPitch = CinemachineCameraTarget.transform.rotation.eulerAngles.x;
        }

        //is_player = GetComponent<HumanInput>() != null; 作成直後に判定して代入させるようにした

        //HUDCanvas = GameObject.Find("HUDCanvas").GetComponent<Canvas>();

        if (is_player)
        {
            robotParameter.MaxHP += (WorldManager.current_instance.gameState.progressStage - 1) * 25;

            boostSlider = HUDCanvas.gameObject.transform.Find("BoostSlider").GetComponent<Slider>();

            GameObject RobotInfo = HUDCanvas.gameObject.transform.Find("RobotInfo").gameObject;

            HPSlider = RobotInfo.gameObject.transform.Find("HPSlider").GetComponent<Slider>();
            HPSlider.maxValue = robotParameter.MaxHP;
            HPSlider.minValue = 0;
            HPSlider.value = HP;

            HPText = RobotInfo.gameObject.transform.Find("HPText").GetComponent<TMPro.TextMeshProUGUI>();

            HPText.text = $"{HP}/{robotParameter.MaxHP}";

            alertImage_forward = HUDCanvas.gameObject.transform.Find("Alert_Forward").GetComponent<Image>();
            alertImage_back = HUDCanvas.gameObject.transform.Find("Alert_Back").GetComponent<Image>();
            alertImage_left = HUDCanvas.gameObject.transform.Find("Alert_Left").GetComponent<Image>();
            alertImage_right = HUDCanvas.gameObject.transform.Find("Alert_Right").GetComponent<Image>();

            dangerImage_forward = HUDCanvas.gameObject.transform.Find("Danger_Forward").GetComponent<Image>();
            dangerImage_back = HUDCanvas.gameObject.transform.Find("Danger_Back").GetComponent<Image>();
            dangerImage_left = HUDCanvas.gameObject.transform.Find("Danger_Left").GetComponent<Image>();
            dangerImage_right = HUDCanvas.gameObject.transform.Find("Danger_Right").GetComponent<Image>();

            uIController_Overlay.origin = this;

            if (rightWeapon != null)
                uIController_Overlay.AddWeapon(rightWeapon);

            if (shoulderWeapon != null)
                uIController_Overlay.AddWeapon(shoulderWeapon);

          
        }

        int shoot_skill_num = 0;
        int slash_skill_num = 0;

        if (robotParameter.itemFlag.HasFlag(ItemFlag.RollingShoot))
        {
            shoot_skill_num++;
        }

        if (robotParameter.itemFlag.HasFlag(ItemFlag.DashSlash))
        {
            slash_skill_num++;
        }

        if (robotParameter.itemFlag.HasFlag(ItemFlag.JumpSlash))
        {
            slash_skill_num++;
        }

        if (robotParameter.itemFlag.HasFlag(ItemFlag.SteadyShoot))
        {
            shoot_skill_num++;
        }

        if (robotParameter.itemFlag.HasFlag(ItemFlag.HorizonSweep))
        {
            slash_skill_num++;
        }

        shoot_skill_Reload_Time = 300 - shoot_skill_num * 60;
        shoot_skill_energy = shoot_skill_energy_max = shoot_skill_num * shoot_skill_Reload_Time;
        slash_skill_Reload_Time = 270 - slash_skill_num * 30;
        slash_skill_energy = slash_skill_energy_max = slash_skill_num * slash_skill_Reload_Time;

        if (robotParameter.itemFlag.HasFlag(ItemFlag.NextDrive))
            robotParameter.Boost_Max = robotParameter.Boost_Max * 2;

        if (robotParameter.itemFlag.HasFlag(ItemFlag.FlightUnit))
        {
            robotParameter.AirMoveSpeed = robotParameter.AirMoveSpeed * 2;
            robotParameter.AscendingAccelerate = robotParameter.AscendingAccelerate * 1.5f;
        }

        if(is_player)
        {
            if (shoot_skill_num > 0)
            {
                shoot_skill_PanelItemObj = Instantiate(shoot_skill_PanelItem_prefab);
                shoot_skill_PanelItem = shoot_skill_PanelItemObj.GetComponent<WeaponPanelItem>();
                shoot_skill_PanelItem.ammoSlider.maxValue = shoot_skill_energy_max;
                shoot_skill_PanelItem.iconImage.sprite = Resources.Load<Sprite>("UI/ShootSkill");
                shoot_skill_PanelItemObj.SetActive(true);

                shoot_skill_PanelItemObj.transform.parent = uIController_Overlay.weaponPanel.transform;
                shoot_skill_PanelItemObj.transform.localScale = Vector3.one;
            }

            if (slash_skill_num > 0)
            {
                slash_skill_PanelItemObj = Instantiate(shoot_skill_PanelItem_prefab);
                slash_skill_PanelItem = slash_skill_PanelItemObj.GetComponent<WeaponPanelItem>();
                slash_skill_PanelItem.ammoSlider.maxValue = slash_skill_energy_max;
                slash_skill_PanelItem.iconImage.sprite = Resources.Load<Sprite>("UI/SlashSkill");

                slash_skill_PanelItemObj.SetActive(true);

                slash_skill_PanelItemObj.transform.parent = uIController_Overlay.weaponPanel.transform;
                slash_skill_PanelItemObj.transform.localScale = Vector3.one;
            }
        }

        if (shoulderWeapon != null)
        {
            if (robotParameter.itemFlag.HasFlag(ItemFlag.ChainFire))
                shoulderWeapon.reloadfactor = 1.5f;
            else
                shoulderWeapon.reloadfactor = 1.0f;
        }

        _hasAnimator = TryGetComponent(out _animator);

        _animator.SetFloat("JumpSpeed", robotParameter.JumpSpeed);

        org_controller_height = _controller.height;
        min_controller_height = _controller.radius * 2;

        //_input = GetComponent<StarterAssetsInputs>();

        AssignAnimationIDs();

        if (is_player)
            boostSlider.value = boostSlider.maxValue = boost = robotParameter.Boost_Max;

        AimTargetRotation_Head = Head.transform.rotation;
        AimTargetRotation_Chest = chest_hint.transform.rotation;

        prev_virtual_targeted_position = virtual_targeted_position = GetCenter();

        if (Target_Robot != null)
        {
            TargetEnemy(Target_Robot);
        }

        HP = robotParameter.MaxHP;

        if (team == null)
        {
            WorldManager.current_instance.AssignToTeam(this);
        }

        if (Sword != null)
        {
            Sword.autovanish = twohanded && !Sword.twohanded;
            Sword.emitting = false;
        }



        if (twohanded)
            animator.Play(ChooseDualwieldStandMotion(), 2);

        if (rightWeapon != null)
        {
            rightWeapon.owner = this;
            //rightWeapon.worldManager = worldManager;
        }

        if (Sword != null)
        {
            Sword.owner = this;
            // Sword.worldManager = worldManager;
        }
        if (shoulderWeapon != null)
        {
            shoulderWeapon.owner = this;
            // shoulderWeapon.worldManager = worldManager;
        }

        spawn_completed = true;

        // _input.worldManager = worldManager;

        if (_input == null)
            _input = GetComponent<InputBase>();

        _rarmaimweight = 0.0f;
        _chestaimweight = 0.0f;

        if (twohanded)
            _barmlayerweight = 1.0f;
        else
            _barmlayerweight = 0.0f;

        UpperBodyMove();

        prev_slash = _input.slash;
        prev_sprint = _input.sprint;
        prev_fire = _input.fire;
        prev_lockswitch = _input.lockswitch;

    }

    private bool ConsumeBoost(int amount)
    {
        if(boost > 0)
        {
            boost -= amount;
            boost_regen_time = robotParameter.BoostRegenDelay;
            return true;
        }
        else
        {
            return false;
        }
    }
    public bool HasPowerSlash()
    {
        return slash_skill_energy >= slash_skill_Reload_Time;
    }

    private bool ConsumeSlash()
    {
        if (HasPowerSlash())
        {
            slash_skill_energy -= slash_skill_Reload_Time;
            return true;
        }
        else
        {
            return false;
        }
    }

    public bool HasPowerShoot()
    {
        return shoot_skill_energy >= shoot_skill_Reload_Time;
    }

    private bool ConsumeShoot()
    {
        if (HasPowerShoot())
        {
            shoot_skill_energy -= shoot_skill_Reload_Time;
            return true;
        }
        else
        {
            return false;
        }
    }

    private void RegenBoost()
    {
        if (robotParameter.itemFlag.HasFlag(ItemFlag.NextDrive))
            boost = Math.Min(boost + robotParameter.BoostRegen*2, robotParameter.Boost_Max);
        else
            boost = Math.Min(boost + robotParameter.BoostRegen, robotParameter.Boost_Max);
    }

    public static float DistanceToLine(Ray ray, Vector3 point)
    {
        return Vector3.Cross(ray.direction, point - ray.origin).magnitude;
    }

    public void OnRobotAdded(RobotController robotController)
    {
        if (is_player)
            uIController_Overlay.AddRobot(robotController);
    }

    public void OnRobotRemoved(RobotController robotController)
    {
        if (is_player)
            uIController_Overlay.RemoveRobot(robotController);
    }

    //bool pausing = false;
    bool prev_down = false;
    bool paused = false;
    protected override void OnFixedUpdateForce()
    {
        if (is_player)
        {
            if (_input.down && !prev_down)
            {
                if (!WorldManager.current_instance.pausing)
                    WorldManager.current_instance.Pause();
                else
                    WorldManager.current_instance.Unpause();
            }

            prev_down = _input.down;
        }

        if (paused || hitstop_timer > 0)
        {
            animator.speed = 0.0f;
        }
        else if (hitslow_timer > 0)
        {
            animator.speed = 0.2f;
        }
        else
            animator.speed = intend_animator_speed;
    }

    static Color ringMenu_enableColor_LMB = new Color(0.0f, 0.5f, 1.0f, 0.90f);
    static Color ringMenu_activeColor_LMB = new Color(0.5f, 0.75f, 1.0f, 0.90f);
    static Color ringMenu_disableColor_LMB = new Color(1.0f, 0.0f, 0.0f, 0.90f);

    static Color ringMenu_enableColor_RMB = new Color(1.0f, 0.5f, 0.75f, 0.90f);
    static Color ringMenu_activeColor_RMB = new Color(1.0f, 0.8f, 0.9f, 0.90f);
    static Color ringMenu_disableColor_RMB = new Color(1.0f, 0.0f, 0.0f, 0.90f);

    static Color getRingMenuColor(bool enable, bool LMB, bool active)
    {
        if (LMB)
        {
            if (active)
                return ringMenu_activeColor_LMB;
            else if(enable)
                return ringMenu_enableColor_LMB;
            else
                return ringMenu_disableColor_LMB;
        }
        else
        {
            if (active)
                return ringMenu_activeColor_RMB;
            else if (enable)
                return ringMenu_enableColor_RMB;
            else
                return ringMenu_disableColor_RMB;
        }
    }

    protected override void OnFixedUpdate()
    {
        if (!dead)
        {
            if (WorldManager.current_instance.finished)
            {
                _input.jump = _input.fire = _input.slash = _input.sprint = false;
                _input.move = Vector2.zero;
            }

            if (hitstop_timer <= 0)
            {
                //ringMenu_Center_LMB_available = false;
                //ringMenu_Center_RMB_available = false;
                ringMenu_Up_LMB_available = false;
                ringMenu_Up_RMB_available = false;
                ringMenu_Down_LMB_available = false;
                ringMenu_Down_RMB_available = false;
                ringMenu_Left_LMB_available = false;
                ringMenu_Left_RMB_available = false;
                ringMenu_Right_LMB_available = false;
                ringMenu_Right_RMB_available = false;
                fire_dispatch = slash_dispatch = false;
            }

            

            _hasAnimator = TryGetComponent(out _animator);

            float mindist = float.MaxValue;
            float minangle = float.MaxValue;
            RobotController nearest_robot = null;

            foreach (var team in WorldManager.current_instance.teams)
            {
                if (team == this.team)
                    continue;

                bool blocked = false;

                if (lockonState == LockonState.FREE)
                {
                    foreach (var robot in team.robotControllers)
                    {
                        Vector3 direction = GetCurrentAimQuaternion() * Vector3.forward;
                        // Vector3 startingPoint = transform.position;

                        Ray ray = new Ray(GetCenter(), direction);
                        float shift = Vector3.Cross(ray.direction, robot.GetCenter() - ray.origin).magnitude;

                        float dist = Vector3.Dot(ray.direction, robot.GetCenter() - ray.origin);

                        float angle = Vector3.Angle(ray.direction, robot.GetCenter() - ray.origin);

                        if (dist > 0.0f)
                        {
                            if (blocked)
                            {
                                if (shift < 2.0f)
                                {
                                    if (dist < mindist)
                                    {
                                        mindist = dist;
                                        nearest_robot = robot;
                                    }
                                }
                            }
                            else
                            {
                                if (shift < 2.0f)
                                {
                                    blocked = true;
                                    mindist = dist;
                                    nearest_robot = robot;
                                }
                                else
                                {
                                    if (angle < minangle)
                                    {
                                        minangle = angle;
                                        nearest_robot = robot;
                                    }
                                }
                            }
                        }

                    }
                }
                else
                {
                    if (Target_Robot)
                    {

                        nearest_robot = Target_Robot;

                        Vector3 direction = GetCurrentAimQuaternion() * Vector3.forward;
                        Vector3 startingPoint = transform.position;

                        Ray ray = new Ray(GetCenter(), direction);
                        float shift = Vector3.Cross(ray.direction, Target_Robot.GetCenter() - ray.origin).magnitude;

                        float dot = Vector3.Dot(ray.direction, Target_Robot.GetCenter() - ray.origin);

                        mindist = dot;
                        blocked = true;
                    }

                }
            }

            if (nearest_robot == null)
            {
                UntargetEnemy();

                Target_Robot = null;
                lockonmode = false;
                //target_chest = null;
                target_head = null;

                if (is_player)
                    uIController_Overlay.target = null;
            }
            else
            {
                if (Target_Robot != nearest_robot)
                    TargetEnemy(nearest_robot);
            }


            if (rightWeapon != null)
                rightWeapon.Target_Robot = Target_Robot;
            if (shoulderWeapon != null)
                shoulderWeapon.Target_Robot = Target_Robot;


            if (is_player)
            {
                uIController_Overlay.lockonState = lockonState;
                uIController_Overlay.lockonmode = lockonmode;

                switch (ringMenuState)
                {
                    case RingMenuState.Close:
                        {
                            if (_input.fire)
                            {
                                uIController_Overlay.ringMenu.SetActive(true);
                                ringMenuState = RingMenuState.Shoot;
                                ringMenuDir = RingMenuDir.Center;
                                ringMenuAccum = Vector2.zero;
                            }
                            else if (_input.slash)
                            {
                                uIController_Overlay.ringMenu.SetActive(true);
                                ringMenuState = RingMenuState.Slash;
                                ringMenuDir = RingMenuDir.Center;
                                ringMenuAccum = Vector2.zero;
                            }

                        }
                        break;
                    case RingMenuState.Shoot:
                        {
                            if (!_input.fire)
                            {
                                fire_dispatch = true;
                                uIController_Overlay.ringMenu.SetActive(false);
                                ringMenuState = RingMenuState.Close;
                            }
                        }
                        break;
                    case RingMenuState.Slash:
                        {
                            if (!_input.slash)
                            {
                                slash_dispatch = true;
                                uIController_Overlay.ringMenu.SetActive(false);
                                ringMenuState = RingMenuState.Close;
                            }
                        }
                        break;
                }

                {

                    // 視点変更時でも機体基準でのアラートにしたいのでここで再計算
                    Quaternion cameraRotation_tmp = Quaternion.Euler(_cinemachineTargetPitch + CameraAngleOverride,
                        _cinemachineTargetYaw, 0.0f);

                    Vector3 cameraPosition_tmp = transform.position + cameraRotation_tmp * offset * transform.lossyScale.x;

                    Transform2 transform_tmp = new Transform2 { position = cameraPosition_tmp, rotation = cameraRotation_tmp, localScale = Vector3.one };


                    alertImage_right.enabled = false;
                    alertImage_left.enabled = false;
                    alertImage_forward.enabled = false;
                    alertImage_back.enabled = false;

                    dangerImage_right.enabled = false;
                    dangerImage_left.enabled = false;
                    dangerImage_forward.enabled = false;
                    dangerImage_back.enabled = false;

                    foreach (var lockingEnemy in lockingEnemys)
                    {
                        if (lockingEnemy)
                        {
                            Vector3 rel = transform_tmp.InverseTransformPoint(lockingEnemy.GetCenter());

                            if (Mathf.Abs(rel.x) > Mathf.Abs(rel.z))
                            {
                                if (rel.x > 0.0f)
                                {
                                    alertImage_right.enabled = true;
                                }
                                else
                                    alertImage_left.enabled = true;
                            }
                            else
                            {
                                if (rel.z > 0.0f)
                                {
                                    alertImage_forward.enabled = true;
                                }
                                else
                                    alertImage_back.enabled = true;
                            }
                        }
                    }

                    foreach (var team in WorldManager.current_instance.teams)
                    {
                        if (team == this.team)
                            continue;

                        foreach (var projectile in team.projectiles)
                        {
                            if (projectile.dead)
                                continue;

                            if (projectile.target==this)
                            {
                                Vector3 rel = transform_tmp.InverseTransformPoint(projectile.position);

                                if(Vector3.Dot((GetCenter() - projectile.position).normalized, projectile.direction.normalized) < 0.0f)
                                    continue;

                                if (Mathf.Abs(rel.x) > Mathf.Abs(rel.z))
                                {
                                    if (rel.x > 0.0f)
                                    {
                                        dangerImage_right.enabled = true;
                                        alertImage_right.enabled = false;
                                    }
                                    else
                                    {
                                        dangerImage_left.enabled = true;
                                        alertImage_left.enabled = false;
                                    }
                                }
                                else
                                {
                                    if (rel.z > 0.0f)
                                    {
                                        dangerImage_forward.enabled = true;
                                        alertImage_forward.enabled = false;
                                    }
                                    else
                                    {
                                        dangerImage_back.enabled = true;
                                        alertImage_back.enabled = false;
                                    }
                                }
                            }
                        }
                    }
                }

                if (shoot_skill_PanelItem != null)
                {
                    shoot_skill_PanelItem.ammoText.text = (shoot_skill_energy / shoot_skill_Reload_Time).ToString();
                    shoot_skill_PanelItem.ammoSlider.value = shoot_skill_energy;
                }

                if (slash_skill_PanelItem != null)
                {
                    slash_skill_PanelItem.ammoText.text = (slash_skill_energy / slash_skill_Reload_Time).ToString();
                    slash_skill_PanelItem.ammoSlider.value = slash_skill_energy;
                }
            }
            else
            {
                fire_dispatch = _input.fire;
                slash_dispatch = _input.slash;
                ringMenuDir = _input.ringMenuDir;
            }

            if (_input.fire_forcedispatch)
            {
                fire_dispatch = true;
                ringMenuDir = _input.ringMenuDir;
            }

            if (_input.slash_forcedispatch)
            {
                slash_dispatch = true;
                ringMenuDir = _input.ringMenuDir;
            }

            LowerBodyMove(); // HEAVYFIREの反動処理変えたから順番入れ替えても大丈夫かも
            UpperBodyMove();

            if (ringMenuState != RingMenuState.Close)
            {
                uIController_Overlay.ringMenu_Left_Cursor.enabled = true;
                uIController_Overlay.ringMenu_Right_Cursor.enabled = true;
                uIController_Overlay.ringMenu_Up_Cursor.enabled = true;
                uIController_Overlay.ringMenu_Down_Cursor.enabled = true;

                uIController_Overlay.ringMenu_Left_Cursor_Big.enabled = false;
                uIController_Overlay.ringMenu_Right_Cursor_Big.enabled = false;
                uIController_Overlay.ringMenu_Up_Cursor_Big.enabled = false;
                uIController_Overlay.ringMenu_Down_Cursor_Big.enabled = false;

                if (ringMenuState == RingMenuState.Shoot)
                {
                    uIController_Overlay.ringMenu_Left_Border.enabled = ringMenu_Left_LMB_available;
                    uIController_Overlay.ringMenu_Right_Border.enabled = ringMenu_Right_LMB_available;
                    uIController_Overlay.ringMenu_Up_Border.enabled  = ringMenu_Up_LMB_available;
                    uIController_Overlay.ringMenu_Down_Border.enabled = ringMenu_Down_LMB_available;

                    uIController_Overlay.ringMenu_Accum_Cursor.enabled
                        = ringMenu_Left_LMB_available || ringMenu_Right_LMB_available || ringMenu_Up_LMB_available || ringMenu_Down_LMB_available;

                    if (shoot_skill_energy >= shoot_skill_Reload_Time)
                    {
                        uIController_Overlay.ringMenu_Left_Border.color =
                        uIController_Overlay.ringMenu_Right_Border.color =
                        uIController_Overlay.ringMenu_Up_Border.color =
                        uIController_Overlay.ringMenu_Down_Border.color =

                        uIController_Overlay.ringMenu_Accum_Cursor.color =
                            getRingMenuColor(true, true, false);

                        switch (ringMenuDir)
                        {
                            case RingMenuDir.Left:
                                uIController_Overlay.ringMenu_Left_Border.color = uIController_Overlay.ringMenu_Accum_Cursor.color = getRingMenuColor(true, true, true);
                                break;
                            case RingMenuDir.Right:
                                uIController_Overlay.ringMenu_Right_Border.color = uIController_Overlay.ringMenu_Accum_Cursor.color = getRingMenuColor(true, true, true);
                                break;
                            case RingMenuDir.Up:
                                uIController_Overlay.ringMenu_Up_Border.color = uIController_Overlay.ringMenu_Accum_Cursor.color = getRingMenuColor(true, true, true);
                                break;
                            case RingMenuDir.Down:
                                uIController_Overlay.ringMenu_Down_Border.color = uIController_Overlay.ringMenu_Accum_Cursor.color = getRingMenuColor(true, true, true);
                                break;
                        }

                    }
                    else
                    {
                        uIController_Overlay.ringMenu_Left_Border.color =
                        uIController_Overlay.ringMenu_Right_Border.color =
                        uIController_Overlay.ringMenu_Up_Border.color =
                        uIController_Overlay.ringMenu_Down_Border.color =

                        uIController_Overlay.ringMenu_Accum_Cursor.color =
                            getRingMenuColor(false, true, false);
                    }
                }
                else
                {
                    uIController_Overlay.ringMenu_Left_Border.enabled = ringMenu_Left_RMB_available;
                    uIController_Overlay.ringMenu_Right_Border.enabled = ringMenu_Right_RMB_available;
                    uIController_Overlay.ringMenu_Up_Border.enabled = ringMenu_Up_RMB_available;
                    uIController_Overlay.ringMenu_Down_Border.enabled = ringMenu_Down_RMB_available;

                    uIController_Overlay.ringMenu_Accum_Cursor.enabled
                        = ringMenu_Left_RMB_available || ringMenu_Right_RMB_available || ringMenu_Up_RMB_available || ringMenu_Down_RMB_available;

                    if (slash_skill_energy >= slash_skill_Reload_Time)
                    {
                        uIController_Overlay.ringMenu_Left_Border.color =
                        uIController_Overlay.ringMenu_Right_Border.color =
                        uIController_Overlay.ringMenu_Up_Border.color =
                        uIController_Overlay.ringMenu_Down_Border.color =

                        uIController_Overlay.ringMenu_Accum_Cursor.color = 

                        getRingMenuColor(true, false, false);

                        switch (ringMenuDir)
                        {
                            case RingMenuDir.Left:
                                uIController_Overlay.ringMenu_Left_Border.color = uIController_Overlay.ringMenu_Accum_Cursor.color = getRingMenuColor(true, false, true);
                                break;
                            case RingMenuDir.Right:
                                uIController_Overlay.ringMenu_Right_Border.color = uIController_Overlay.ringMenu_Accum_Cursor.color = getRingMenuColor(true, false, true);
                                break;
                            case RingMenuDir.Up:
                                uIController_Overlay.ringMenu_Up_Border.color = uIController_Overlay.ringMenu_Accum_Cursor.color = getRingMenuColor(true, false, true);
                                break;
                            case RingMenuDir.Down:
                                uIController_Overlay.ringMenu_Down_Border.color = uIController_Overlay.ringMenu_Accum_Cursor.color = getRingMenuColor(true, false, true);
                                break;
                        }

                    }
                    else
                    {
                        uIController_Overlay.ringMenu_Left_Border.color =
                        uIController_Overlay.ringMenu_Right_Border.color =
                        uIController_Overlay.ringMenu_Up_Border.color =
                        uIController_Overlay.ringMenu_Down_Border.color =

                        uIController_Overlay.ringMenu_Accum_Cursor.color =

                        getRingMenuColor(false, false, false);
                    }
                }

            

                if (ringMenuAccum.x >= 1.0f && ((ringMenuState == RingMenuState.Shoot && ringMenu_Right_LMB_available)
                        || (ringMenuState == RingMenuState.Slash && ringMenu_Right_RMB_available)))
                {
                        ringMenuDir = RingMenuDir.Right;
                }
                else if (ringMenuAccum.x <= -1.0f && ((ringMenuState == RingMenuState.Shoot && ringMenu_Left_LMB_available)
                        || (ringMenuState == RingMenuState.Slash && ringMenu_Left_RMB_available)))
                {
                        ringMenuDir = RingMenuDir.Left;
                }
                else if (ringMenuAccum.y >= 1.0f && ((ringMenuState == RingMenuState.Shoot && ringMenu_Down_LMB_available)
                        || (ringMenuState == RingMenuState.Slash && ringMenu_Down_RMB_available)))
                {
                        ringMenuDir = RingMenuDir.Down;
                }
                else if (ringMenuAccum.y <= -1.0f && ((ringMenuState == RingMenuState.Shoot && ringMenu_Up_LMB_available)
                        || (ringMenuState == RingMenuState.Slash && ringMenu_Up_RMB_available)))
                {
                        ringMenuDir = RingMenuDir.Up;
                }

               

                switch (ringMenuDir)
                {
                    case RingMenuDir.Left:
                        if (_input.look.x > 0.0f && ringMenuAccum.x < 0.0f)
                            ringMenuAccum.x = 0.0f;
                            break;
                    case RingMenuDir.Right:
                        if (_input.look.x < 0.0f && ringMenuAccum.x > 0.0f)
                            ringMenuAccum.x = 0.0f;
                        break;
                    case RingMenuDir.Up:
                        if (_input.look.y > 0.0f && ringMenuAccum.y < 0.0f)
                            ringMenuAccum.y = 0.0f;
                        break;
                    case RingMenuDir.Down:
                        if (_input.look.y < 0.0f && ringMenuAccum.y > 0.0f)
                            ringMenuAccum.y = 0.0f;
                        break;
                }

                ringMenuAccum.x = Mathf.Clamp(ringMenuAccum.x + _input.look.x, -1.0f, 1.0f);
                ringMenuAccum.y = Mathf.Clamp(ringMenuAccum.y + _input.look.y, -1.0f, 1.0f);



                uIController_Overlay.ringMenu_Accum_Cursor.rectTransform.localPosition =
                    new Vector2(ringMenuAccum.x * 160.0f / 1.0f,-ringMenuAccum.y * 160.0f / 1.0f);
            }
        }
        else
        {
            if (death_timer == death_timer_max)
            {

                UntargetEnemy();

                for (int i = 0; i < lockingEnemys.Count; i++)
                {
                    lockingEnemys[i].PurgeTarget(this);
                }

                if (is_player)
                    uIController_Overlay.origin = null;

                if (rightWeapon != null)
                {
                    uIController_Overlay.RemoveWeapon(rightWeapon);
                    rightWeapon.Destroy_Called_By_Unit();

                }
                if (shoulderWeapon != null)
                {
                    uIController_Overlay.RemoveWeapon(shoulderWeapon);
                    shoulderWeapon.Destroy_Called_By_Unit();
                }

                if(shoot_skill_PanelItem != null)
                {
                    GameObject.Destroy(shoot_skill_PanelItemObj);
                }

                if(slash_skill_PanelItemObj != null)
                {
                    GameObject.Destroy(slash_skill_PanelItemObj);
                }

                WorldManager.current_instance.HandleRemoveUnit(this, finish_dealer, finish_dir);
            }
            else if (death_timer <= 0)
            {
                GameObject.Instantiate(explode_prefab, transform.position, Quaternion.identity);
                GameObject.Destroy(gameObject);
            }
            else
            {
                DeadBodyMove();
            }

            death_timer--;
        }

        prev_slash = _input.slash;
        prev_sprint = _input.sprint;

        if (!_input.sprint_once)
            sprint_once_consumed = false;

        prev_fire = _input.fire;
    }

    private void DeadBodyMove()
    {
        if (rightWeapon != null)
            rightWeapon.trigger = false;

        if (shoulderWeapon != null)
            shoulderWeapon.trigger = false;

        if (hitslow_timer <= 0 && hitstop_timer <= 0)
        {


            bool chest_pitch_aim = false;


            switch (upperBodyState)
            {
                case UpperBodyState.KNOCKBACK:
                case UpperBodyState.DOWN:
                case UpperBodyState.GETUP:
                    _chestaimweight = 0.0f;
                    _headaimweight = 0.0f;
                    _rarmaimweight = 0.0f;
                    _barmlayerweight = 0.0f;
                    lockonState = LockonState.FREE;
                    break;
            }


            headmultiAimConstraint.weight = _headaimweight;

            //headmultiAimConstraint.weight = 1.0f;

            Quaternion target_rot_head;
            Quaternion target_rot_chest;
            Quaternion target_rot_rhand;

            Quaternion q_aim_global = Quaternion.LookRotation(-aiming_hint.transform.forward, new Vector3(0.0f, 1.0f, 0.0f));

            overrideTransform.data.position = shoulder_hint.transform.position;
            overrideTransform.data.rotation = (q_aim_global * Quaternion.Euler(-90.0f, 0.0f, 0.0f)).eulerAngles;

            target_rot_head = Head.transform.rotation;
            target_rot_chest = chest_hint.transform.rotation;
            target_rot_rhand = chest_hint.transform.rotation;


            AimTargetRotation_Head = target_rot_head;
            AimHelper_Head.transform.position = Head.transform.position + AimTargetRotation_Head * Vector3.forward * 3;
            AimTargetRotation_Chest = target_rot_chest;

            Vector3 chestAim_Dir = AimTargetRotation_Chest * Vector3.forward * 3;

            if (!chest_pitch_aim)
                chestAim_Dir.y = 0.0f;

            AimHelper_Chest.transform.position = Chest.transform.position + chestAim_Dir;

            chestmultiAimConstraint.weight = _chestaimweight;

            AimHelper_RHand.transform.position = RHand.transform.position + target_rot_rhand * Vector3.forward * 3;
            rhandmultiAimConstraint.weight = aiming_factor;

            if(rightWeapon != null && rightWeapon.dualwielded)
                lhandmultiAimConstraint.weight = aiming_factor;
            else
                lhandmultiAimConstraint.weight = 0.0f;

            overrideTransform.weight = _rarmaimweight;

            animator.SetLayerWeight(2, _barmlayerweight);

            if (!twohanded)
                animator.SetLayerWeight(1, _rarmaimweight);

            float targetSpeed = 0.0f;

            switch (lowerBodyState)
            {
                case LowerBodyState.DOWN:
                    {
                        _animationBlend = 0.0f;

                        switch (lowerBodyState)
                        {
                            case LowerBodyState.DOWN:
                                {
                                    JumpAndGravity();
                                    GroundedCheck();
                                }
                                break;
                        }

                        break;
                    }
                case LowerBodyState.KNOCKBACK:
                    {

                        // a reference to the players current horizontal velocity
                        float currentHorizontalSpeed = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude;
                        float speedOffset = 0.1f;

                        targetSpeed = 0.0f;

                        if (speed_overrideby_knockback) // リセットは末尾で。（こことかでやる作りだと漏れたときのバグが怖い）
                        {

                        }
                        // accelerate or decelerate to target speed
                        else if (
                            //currentHorizontalSpeed < targetSpeed - speedOffset ||
                            currentHorizontalSpeed > targetSpeed + speedOffset
                            )
                        {
                            // creates curved result rather than a linear one giving a more organic speed change
                            // note T in Lerp is clamped, so we don't need to clamp our speed
                            _speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed,
                                Time.deltaTime * robotParameter.SpeedChangeRate);

                            // round speed to 3 decimal places
                            _speed = Mathf.Round(_speed * 1000f) / 1000f;
                        }

                        if (event_knockbacked)
                        {
                            TransitLowerBodyState(LowerBodyState.STAND);

                        }

                        JumpAndGravity();
                        GroundedCheck();
                    }
                    break;
            }
        }

        bool hitslow_now = false;
        bool hitstop_now = false;

        if (hitslow_timer > 0)
        {
            hitslow_timer--;

            hitslow_now = true;
        }

        if (hitstop_timer > 0)
        {
            hitstop_timer--;

            hitstop_now = true;
        }

        if (!hitslow_now && !hitstop_now)
        {
            if (lowerBodyState == LowerBodyState.KNOCKBACK || lowerBodyState == LowerBodyState.DOWN)
            {

                Vector3 targetDirection;


                targetDirection = knockbackdir;


                //transform.rotation = Quaternion.Euler(0.0f, Mathf.MoveTowardsAngle(transform.eulerAngles.y, steptargetrotation, 1.0f), 0.0f);

                // move the player
                MoveAccordingTerrain(targetDirection.normalized * (_speed * Time.deltaTime) +
                                 new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);
            }
        }

        if (!hitslow_now && !hitstop_now)
            speed_overrideby_knockback = false;
    }


    private void AssignAnimationIDs()
    {
        _animIDVerticalSpeed = Animator.StringToHash("VerticalSpeed");
        _animIDGround = Animator.StringToHash("Ground");
        _animIDStand = Animator.StringToHash("Stand");
        _animIDWalk = Animator.StringToHash("Walk");
        _animIDJump = Animator.StringToHash("Jump");
        _animIDAir = Animator.StringToHash("Air");

        _animIDStep_Left = Animator.StringToHash("Step_Left");
        _animIDStep_Right = Animator.StringToHash("Step_Right");
        _animIDStep_Front = Animator.StringToHash("Step_Front");
        _animIDStep_Back = Animator.StringToHash("Step_Back");

        _animIDDash = Animator.StringToHash("Dash");

        _animIDKnockback_Back = Animator.StringToHash("KnockBack_Back");
        _animIDKnockback_Front = Animator.StringToHash("KnockBack_Front");
        _animIDKnockback_Right = Animator.StringToHash("KnockBack_Right");
        _animIDKnockback_Left = Animator.StringToHash("KnockBack_Left");

        _animIDKnockback_Strong_Back = Animator.StringToHash("KnockBack_Strong_Back");
        _animIDKnockback_Strong_Front = Animator.StringToHash("KnockBack_Strong_Front");
        _animIDKnockback_Strong_Right = Animator.StringToHash("KnockBack_Strong_Right");
        _animIDKnockback_Strong_Left = Animator.StringToHash("KnockBack_Strong_Left");

        _animIDDown = Animator.StringToHash("Down");
        _animIDGetup = Animator.StringToHash("Getup");

        _animIDStand2 = Animator.StringToHash("Stand2");
        _animIDStand3 = Animator.StringToHash("Stand3");
        _animIDStand4 = Animator.StringToHash("Stand4");
        _animIDStand5 = Animator.StringToHash("Stand5");

        _animIDSubFire = Animator.StringToHash("SubFire");

        _animIDHeavyFire = Animator.StringToHash("HeavyFire");



        _animIDRollingFire_Left = Animator.StringToHash("RollingFire_Left");
        _animIDRollingFire_Right = Animator.StringToHash("RollingFire_Right");
        _animIDRollingFire2_Left = Animator.StringToHash("RollingFire2_Left");
        _animIDRollingFire2_Right = Animator.StringToHash("RollingFire2_Right");
        _animIDRollingFire3_Left = Animator.StringToHash("RollingFire3_Left");
        _animIDRollingFire3_Right = Animator.StringToHash("RollingFire3_Right");
        _animIDRollingFire4_Left = Animator.StringToHash("RollingFire4_Left");
        _animIDRollingFire4_Right = Animator.StringToHash("RollingFire4_Right");
        _animIDRollingFire5_Left = Animator.StringToHash("RollingFire5_Left");
        _animIDRollingFire5_Right = Animator.StringToHash("RollingFire5_Right");

        _animIDSnipeFire = Animator.StringToHash("SnipeFire");
        _animIDSnipeFire2 = Animator.StringToHash("SnipeFire2");
        _animIDSnipeFire3 = Animator.StringToHash("SnipeFire3");
        _animIDSnipeFire4 = Animator.StringToHash("SnipeFire4");

        _animIDSweep_Left = Animator.StringToHash("Sweep_Left");
        _animIDSweep_Right = Animator.StringToHash("Sweep_Right");
    }

    Collider[] stompHit = new Collider[16];

    private void GroundedCheck()
    {
        // set sphere position, with offset
        Vector3 spherePosition;

        if (lowerBodyState == LowerBodyState.DOWN)
            spherePosition = new Vector3(transform.position.x, transform.position.y + 3.4f,
                transform.position.z);
        else
            spherePosition = transform.TransformPoint(_controller.center) + new Vector3(0.0f, GroundedOffset, 0.0f);

        Grounded = Physics.CheckSphere(spherePosition, GroundedRadius, GroundLayers,
            QueryTriggerInteraction.Ignore);

        if (_controller.isGrounded)
            Grounded = true;

        switch (lowerBodyState)
        {
            case LowerBodyState.AIR:
            case LowerBodyState.DASH:
            case LowerBodyState.AIRROTATE:
                if (Grounded)
                {
                    if (upperBodyState == UpperBodyState.FIRE)
                    {
                        if (fire_done)
                        {
                            fire_followthrough = 0;
                        }

                        if (robotParameter.itemFlag.HasFlag(ItemFlag.SkilledLanding))
                            TransitLowerBodyState(LowerBodyState.STAND);
                        else
                            TransitLowerBodyState(LowerBodyState.GROUND);
                    }
                    else
                        TransitLowerBodyState(LowerBodyState.GROUND);
                }
                break;
            case LowerBodyState.AIRFIRE:

                if (Grounded)
                {
                    if (robotParameter.itemFlag.HasFlag(ItemFlag.SkilledLanding))
                    {
                        TransitLowerBodyState(LowerBodyState.STAND);
                        if (fire_done)
                            fire_followthrough = 0;
                    }
                    else
                        TransitLowerBodyState(LowerBodyState.GROUND_FIRE);
                }
                break;
            case LowerBodyState.AIRSUBFIRE:
                if (Grounded)
                {
                    if (robotParameter.itemFlag.HasFlag(ItemFlag.SkilledLanding))
                    {
                        TransitLowerBodyState(LowerBodyState.STAND);
                        if (fire_done)
                            fire_followthrough = 0;
                    }
                    else
                        TransitLowerBodyState(LowerBodyState.GROUND_SUBFIRE);
                }
                break;
            case LowerBodyState.AIRHEAVYFIRE:
                if (Grounded)
                {
                    if (robotParameter.itemFlag.HasFlag(ItemFlag.SkilledLanding))
                    {
                        TransitLowerBodyState(LowerBodyState.STAND);
                        if (fire_done)
                            fire_followthrough = 0;
                    }
                    else
                        TransitLowerBodyState(LowerBodyState.GROUND_HEAVYFIRE);
                }
                break;
            case LowerBodyState.AIRSTEADYHEAVYFIRE:
                if (Grounded)
                {
                    TransitLowerBodyState(LowerBodyState.GROUND);
                    upperBodyState = UpperBodyState.STAND;
                }
                break;

            case LowerBodyState.STAND:
            case LowerBodyState.WALK:
            case LowerBodyState.STEP:
                if (!Grounded)
                {
                    TransitLowerBodyState(LowerBodyState.AIR);
                }
                break;
            case LowerBodyState.JumpSlash:
                if (Sword.slashing)
                {
                    Vector3 point0 = transform.position + _controller.center;
                    Vector3 point1 = transform.position + _controller.center;

                    point0.y -= _controller.height / 2 + _controller.radius;

                    int numhit = Physics.OverlapCapsuleNonAlloc(point0, point1, _controller.radius, stompHit, 1 << 6);

                    for (int idx_hit = 0; idx_hit < numhit; idx_hit++)
                    {


                        if (Sword.hitHistory.Contains(stompHit[idx_hit].gameObject))
                            continue;

                        Sword.hitHistory[Sword.hitHistoryCount++] = stompHit[idx_hit].gameObject;



                        RobotController robotController = stompHit[idx_hit].gameObject.GetComponentInParent<RobotController>();


                        if (robotController != null)
                        {
                            if (robotController.team == team)
                                continue;

                            if (!robotController.has_hitbox)
                                continue;

                            if (Sword.hitHistoryRC.Contains(robotController))
                                continue;



                            Sword.hitHistoryRC[Sword.hitHistoryRCCount++] = robotController;

                            Vector3 diff = robotController.GetCenter() - GetCenter();

                            diff.y = 0.0f;

                            robotController.TakeDamage(point0 + Vector3.down * _controller.radius, diff.normalized, Sword.damage, KnockBackType_Deal.Finish, this);

                            GameObject.Instantiate(stompHitEffect_prefab, point0 + Vector3.down * _controller.radius, Quaternion.identity);
                        }


                    }
                }
                break;
        }


    }

    private void OnEnable()
    {
        StartCoroutine(nameof(UpdateLateFixedUpdate));
    }

    private void OnDisable()
    {
        StopCoroutine(nameof(UpdateLateFixedUpdate));
    }

    private void LateFixedUpdate()
    {
        CameraAndLockon();

        if (!WorldManager.current_instance.finished && !WorldManager.current_instance.attention)
        {
            if (CinemachineCameraTarget != null)
            {
                CinemachineCameraTarget.transform.position = cameraPosition;
                CinemachineCameraTarget.transform.rotation = cameraRotation;
            }
        }

        if (Target_Robot != null)
        {
            if (aiming_factor < aiming_begin_aiming_factor_current)
            {
                virtual_targeting_position_forUI = Target_Robot.GetCurrentTargetedPosition();

                //if (is_player)
                //    uIController_Overlay.aim_fixed = true;
            }
            else
            {
                Vector3 a = virtual_targeting_position_forUI - GetCenter();
                Vector3 b = Target_Robot.GetCurrentTargetedPosition() - GetCenter();

                float angle = Vector3.Angle(a, b);

                float aiming_angle_speed_effective = aiming_angle_speed_current;

                aiming_angle_speed_effective += angle * 0.05f;

                if (robotParameter.itemFlag.HasFlag(ItemFlag.TrackingSystem))
                    aiming_angle_speed_effective *= 2.0f;

                if (angle < aiming_angle_speed_effective)
                {
                    //if (is_player)
                    //    uIController_Overlay.aim_fixed = true;

                    virtual_targeting_position_forUI = GetCenter() + b;
                }
                else
                {
                    //if (is_player)
                    //    uIController_Overlay.aim_fixed = false;

                    virtual_targeting_position_forUI = GetCenter() + Vector3.RotateTowards(a, b, aiming_angle_speed_effective * Mathf.Deg2Rad, float.MaxValue);
                }
            }

        }
        else
        {
            if (is_player)
            {
                //uIController_Overlay.aiming = false;
                //uIController_Overlay.aim_fixed = false;
            }
        }
    }

    private IEnumerator UpdateLateFixedUpdate()
    {
        var waitForFixedUpdate = new WaitForFixedUpdate();


        while (true)
        {
            yield return waitForFixedUpdate;
            LateFixedUpdate();
        }
    }

    private void LateUpdate()
    {
        if (!(Target_Robot != null && lockonState != LockonState.FREE) && !WorldManager.current_instance.finished)
        {

            if (_input.look.sqrMagnitude >= _threshold && !LockCameraPosition && ringMenuState == RingMenuState.Close)
            {
                //Don't multiply mouse input by Time.deltaTime;
                //float deltaTimeMultiplier = IsCurrentDeviceMouse ? 1.0f : Time.deltaTime;
                float deltaTimeMultiplier = 1.5f;

                _cinemachineTargetYaw += _input.look.x * deltaTimeMultiplier;
                _cinemachineTargetPitch += _input.look.y * deltaTimeMultiplier;
            }
        }
    }

    static public Quaternion GetTargetQuaternionForView_FromTransform(RobotController target, Transform2 _transform)
    {
        return GetTargetQuaternionForView_FromTransform(target.GetCenter(), _transform);
    }

    static public Quaternion GetTargetQuaternionForView_FromTransform(Vector3 target_center, Transform2 _transform)
    {
        Quaternion qtarget = Quaternion.LookRotation(target_center - GetCenterFromTransform(_transform), Vector3.up);

        Vector3 vtarget = qtarget.eulerAngles;

        vtarget.x += 10.0f;

        return Quaternion.Euler(vtarget);
    }

    // AIから呼びされるので
    public Quaternion GetTargetQuaternionForView(RobotController target)
    {
        return GetTargetQuaternionForView_FromTransform(target, new Transform2(transform));
    }

    private Quaternion GetCurrentAimQuaternion()
    {
        Quaternion qtarget = cameraRotation;

        Vector3 vtarget = qtarget.eulerAngles;

        vtarget.x -= 10.0f;

        return Quaternion.Euler(vtarget);
    }



    private void CameraAndLockon()
    {
        int cam_norm0_infight1_seed2 = 0;

        if (Target_Robot != null &&
                        (
                        lowerBodyState == LowerBodyState.SLASH
       
                        || lowerBodyState == LowerBodyState.SLASH_DASH
                     
                        
                   //|| lowerBodyState == LowerBodyState.JumpSlash_Jump
                   //|| lowerBodyState == LowerBodyState.JumpSlash
                   ) && lockonState != LockonState.FREE
                   )
        {
            float dist_enemy = float.MaxValue;

            dist_enemy = (GetCenter() - Target_Robot.GetCenter()).magnitude;

            if (
                (subState_Slash != SubState_Slash.AirSlashSeed && subState_Slash != SubState_Slash.SlideSlashSeed)
              )
            {
                cam_norm0_infight1_seed2 = dist_enemy < 20.0f ? 1 : 0;
            }
            else if (lowerBodyState == LowerBodyState.SLASH && slash_count >= Sword.slashMotionInfo[subState_Slash].num - 1)
            {
                cam_norm0_infight1_seed2 = dist_enemy < 20.0f ? 2 : 0;
            }


        }

        if (cam_norm0_infight1_seed2!=0)
        {
            if (is_player)
                uIController_Overlay.infight = true;

            Vector3 off_hori = GetCenter() - Target_Robot.GetCenter();
            off_hori.y = 0.0f;

            if (cam_norm0_infight1_seed2 == 1)
            {
                if (Sword.dashslash_cutthrough && (lowerBodyState == LowerBodyState.SLASH || lowerBodyState == LowerBodyState.SLASH_DASH) && subState_Slash == SubState_Slash.DashSlash)
                {
                    if (!slash_camera_offset_set)
                    {
                        slash_camera_offset = Quaternion.AngleAxis(180.0f, Vector3.up) * (off_hori).normalized * 20.0f;
                    }
                }
                else
                    slash_camera_offset = Quaternion.AngleAxis(90.0f, Vector3.up) * (off_hori).normalized * 20.0f;
            }
            else
            {
                if(subState_Slash == SubState_Slash.AirSlashSeed)
                    slash_camera_offset = Quaternion.AngleAxis(90.0f, Vector3.up) *  off_hori.normalized * 15.0f+ Vector3.up*5.0f;
                else
                    slash_camera_offset = Quaternion.AngleAxis(-90.0f, Vector3.up) * off_hori.normalized * 15.0f + Vector3.up * 5.0f;
            }

            slash_camera_offset_set = true;

            Vector3 lookat = (GetCenter() + Target_Robot.GetCenter()) / 2;

            cameraPosition = lookat + slash_camera_offset;

            //cameraPosition = Vector3.Lerp(cameraPosition, lookat + slash_camera_offset, cameraPosition_smooth);

            cameraRotation = Quaternion.LookRotation(-slash_camera_offset);

            //cameraRotation = Quaternion.Lerp(cameraRotation, Quaternion.LookRotation(-slash_camera_offset), cameraRotation_smooth);

            Quaternion q = GetTargetQuaternionForView(Target_Robot);

            _cinemachineTargetYaw = q.eulerAngles.y;
            _cinemachineTargetPitch = q.eulerAngles.x;

            if (_cinemachineTargetPitch > 180.0f)
                _cinemachineTargetPitch -= 360.0f;

            lockonState = LockonState.LOCKON;


        }
        else
        {
            if (is_player)
                uIController_Overlay.infight = false;

            slash_camera_offset_set = false;

            if (Target_Robot != null)
            {
                if (lockonState == LockonState.FREE)
                {
                    if (lockonmode)
                    {
                        StartSeeking();
                    }
                }

                if (lockonState == LockonState.SEEKING)
                {
#if !ACCURATE_SEEK
                    Quaternion cameraRotation_current = Quaternion.Euler(_cinemachineTargetPitch + CameraAngleOverride,
                            _cinemachineTargetYaw, 0.0f);


                    float angle = Quaternion.Angle(cameraRotation_current, GetTargetQuaternionForView(Target_Robot));

                    if (angle < 1.0f * lockon_multiplier)
                    {
                        lockonState = LockonState.LOCKON;
                    }
                    else
                    {
                        Quaternion q = Quaternion.RotateTowards(cameraRotation_current, GetTargetQuaternionForView(Target_Robot), 1.0f * lockon_multiplier);

                        _cinemachineTargetYaw = q.eulerAngles.y;
                        _cinemachineTargetPitch = q.eulerAngles.x;

                        if (_cinemachineTargetPitch > 180.0f)
                            _cinemachineTargetPitch -= 360.0f;
                    }
#else
                    if (seek_time <= 0)
                    {
                        lockonState = LockonState.LOCKON;

                        Quaternion q = GetTargetQuaternionForView(Target_Robot);

                        _cinemachineTargetYaw = q.eulerAngles.y;
                        _cinemachineTargetPitch = q.eulerAngles.x;
                    }
                    else
                    {
                        float angle = Quaternion.Angle(GetTargetQuaternionForView(Target_Robot), cameraRotation);

                        Quaternion q = Quaternion.RotateTowards(cameraRotation, GetTargetQuaternionForView(Target_Robot), angle / seek_time);

                        _cinemachineTargetYaw = q.eulerAngles.y;
                        _cinemachineTargetPitch = q.eulerAngles.x;

                        seek_time--;
                    }

                    if (_cinemachineTargetPitch > 180.0f)
                        _cinemachineTargetPitch -= 360.0f;
#endif                        
                }

                if (lockonState == LockonState.LOCKON)
                {
                    Quaternion q = GetTargetQuaternionForView(Target_Robot);

                    _cinemachineTargetYaw = q.eulerAngles.y;
                    _cinemachineTargetPitch = q.eulerAngles.x;

                    if (_cinemachineTargetPitch > 180.0f)
                        _cinemachineTargetPitch -= 360.0f;

                }
            }
            else
            {
                lockonState = LockonState.FREE;
                lockonmode = false;
            }

            // clamp our rotations so our values are limited 360 degrees
            _cinemachineTargetYaw = ClampAngle(_cinemachineTargetYaw, float.MinValue, float.MaxValue);

            _cinemachineTargetPitch = Mathf.Clamp(_cinemachineTargetPitch, TopClamp, BottomClamp);

            // Cinemachine will follow this target
            if (prev_cam_type != 0)
            {
                cameraRotation = Quaternion.Euler(_cinemachineTargetPitch + CameraAngleOverride,
                    _cinemachineTargetYaw, 0.0f);
                cameraPosition = transform.position + cameraRotation * offset * transform.lossyScale.x;
            }
            else
            {
                cameraRotation = Quaternion.Lerp(cameraRotation, Quaternion.Euler(_cinemachineTargetPitch + CameraAngleOverride,
                    _cinemachineTargetYaw, 0.0f), cameraRotation_smooth);
                cameraPosition = Vector3.Lerp(cameraPosition, transform.position + cameraRotation * offset * transform.lossyScale.x, cameraPosition_smooth);
            }


        }

        prev_cam_type = cam_norm0_infight1_seed2;

        if (Target_Robot != null)
        {
            if (_input.lockswitch && !prev_lockswitch)
            {
                lockonmode = !lockonmode;
            }
        }

        prev_lockswitch = _input.lockswitch;
    }

    float aiming_begin_aiming_factor_current = 0.0f;
    float aiming_angle_speed_current = 0.0f;
    [NonSerialized]public float aiming_factor = 0.0f;
    private void UpperBodyMove()
    {
        if (hitstop_timer > 0)
        {
            // トリガーホールド実装時に実装変えた方がいい…ように見えて、
            // 実際はフリックとの兼ね合いでホールドが難しいからずっとこのままでよさそう

            if (rightWeapon != null)
                rightWeapon.trigger = false;

            if (shoulderWeapon != null)
                shoulderWeapon.trigger = false;

            return;
        }

        bool head_no_aim_smooth = false;
        bool chest_no_aim_smooth = false;

        float rhandaimweight_thisframe = 0.0f;

        bool chest_pitch_aim = false;

        bool rightWeapon_trigger_thisframe = false;
        bool shoulderWeapon_trigger_thisframe = false;

        bool current_aiming = false;
        bool tracking_current = false;

        bool miragecloud_invalid = false;
        bool massillusion_invalid = false;

        switch (upperBodyState)
        {
            case UpperBodyState.FIRE:
            case UpperBodyState.ROLLINGFIRE:
            case UpperBodyState.STEADYFIRE:
                {
                    miragecloud_invalid = true;

                    if (upperBodyState == UpperBodyState.FIRE || upperBodyState == UpperBodyState.STEADYFIRE)
                    {
                        _headaimweight = Mathf.Min(1.0f, _headaimweight + 0.10f * firing_multiplier);
                        _rarmaimweight = Mathf.Min(1.0f, _rarmaimweight + 0.04f * firing_multiplier);
                        _chestaimweight = Mathf.Min(1.0f, _chestaimweight + 0.04f * firing_multiplier);

                        if (twohanded || upperBodyState == UpperBodyState.STEADYFIRE)
                        {
                            aiming_factor = animator.GetCurrentAnimatorStateInfo(2).normalizedTime;
                            rhandaimweight_thisframe = Mathf.Clamp((aiming_factor - 0.70f) * 4, 0.0f, 1.0f);
                            _barmlayerweight = Mathf.Min(1.0f, _barmlayerweight + 0.08f * firing_multiplier);
                            chest_pitch_aim = true;
                        }
                        else
                        {
                            aiming_factor = animator.GetCurrentAnimatorStateInfo(1).normalizedTime;
                            rhandaimweight_thisframe = Mathf.Clamp((aiming_factor - 0.70f) * 4, 0.0f, 1.0f);
                        }
                    }
                    else // upperBodyState == UpperBodyState.ROLLINGFIRE
                    {
                        _headaimweight = 0.0f;

                        if (!rightWeapon.carrying)
                        {
                            _rarmaimweight = 0.0f;
                            _chestaimweight = 0.0f;
                            rhandaimweight_thisframe = 0.0f;
                        }
                        else
                        {
                            float time = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                            float shooting_1st = Mathf.Abs(time - 0.48f);
                            float shooting_2nd = Mathf.Abs(time - 1.00f);

                            float shooting = Mathf.Min(shooting_1st, shooting_2nd);

                            float f = Mathf.Clamp( (1.0f - shooting*8.0f), 0.0f, 1.0f);

                            _rarmaimweight = f;
                            _chestaimweight = f;
                            rhandaimweight_thisframe = f;
                            chest_pitch_aim = true;
                        }

                        chest_no_aim_smooth = true;
                        _barmlayerweight = 0.0f;
                        aiming_factor = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                    }

                    if (!fire_done)
                    {
                        bool shoot = false;

                        if (upperBodyState == UpperBodyState.ROLLINGFIRE)
                        {
                            shoot = event_rollingfired || event_fired;
                        }
                        else
                        {
                            shoot = event_fired;
                        }

                        if (shoot)
                        {
                            fire_done = event_fired;
#if !ACCURATE_SEEK
                            if (lockonState == LockonState.LOCKON)
#else
                            if (lockonState != LockonState.FREE)
#endif
                            {
                                rightWeapon.Target_Robot = Target_Robot;
                            }
                            else
                            {
                                rightWeapon.Target_Robot = null;

                                lockonState = LockonState.FREE;
                            }

                            switch(upperBodyState)
                            {
                                case UpperBodyState.STEADYFIRE:
                                    rightWeapon.shotModifier = Weapon.ShotModifier.CHARGED;
                                    break;
                                case UpperBodyState.ROLLINGFIRE:
                                    if (rightWeapon.carrying)
                                        rightWeapon.shotModifier = Weapon.ShotModifier.BURST2;
                                    else
                                        rightWeapon.shotModifier = Weapon.ShotModifier.BURST3;
                                    break;
                                default:
                                    rightWeapon.shotModifier = Weapon.ShotModifier.NORMAL;
                                    break;
                            }

                            if (upperBodyState != UpperBodyState.STEADYFIRE)
                            {
                                if (!(upperBodyState == UpperBodyState.ROLLINGFIRE && rightWeapon.shottype != Weapon.ShotType.SINGLE))
                                {
                                    rightWeapon_trigger_thisframe = true;
                                    fire_followthrough = rightWeapon.fire_followthrough;
                                }
                                else
                                {
                                    rightWeapon_trigger_thisframe = event_rollingfired;
                                    fire_followthrough = fire_dispatch_triggerhold = 0;
                                }
                            }
                            else
                            {
                                rightWeapon_trigger_thisframe = true;
                                fire_followthrough = 30;
                            }

                            if (upperBodyState == UpperBodyState.ROLLINGFIRE)
                            {
                                if(rightWeapon.shottype == Weapon.ShotType.SINGLE)
                                    event_rollingfired = false;

                                if (event_fired)
                                {
                                    upperBodyState = UpperBodyState.FIRE;
                                    if (lowerBodyState == LowerBodyState.ROLLINGFIRE)
                                    {
                                        if (ground_boost_now)
                                            TransitLowerBodyState(LowerBodyState.FIRE);
                                        else
                                            TransitLowerBodyState(LowerBodyState.STAND);
                                    }
                                    else // lowerBodyState == LowerBodyState.AIRROLLINGFIRE
                                        TransitLowerBodyState(LowerBodyState.AIR);

                                    rollingfire_followthrough = true;
                                }
                            }
                        }
                    }
                    else
                    {
                        fire_followthrough--;

                        if ((fire_dispatch && ringMenuDir == RingMenuDir.Center) || rightWeapon.forceHold)
                            fire_dispatch_triggerhold = fire_dispatch_triggerhold_max;

                        if (rightWeapon.canHold && fire_dispatch_triggerhold > 0)
                        {
                            rightWeapon_trigger_thisframe = true;

                            if (upperBodyState != UpperBodyState.STEADYFIRE)
                            {
                                fire_followthrough = rightWeapon.fire_followthrough;
                            }
                            else
                            {
                                fire_followthrough = 30;
                            }
                        }
                        else
                        {
                            //rightWeapon.trigger = false;
                        }

                        if (fire_dispatch_triggerhold > 0)
                            fire_dispatch_triggerhold--;

                        if (fire_followthrough <= 0)
                        {
                            upperBodyState = UpperBodyState.STAND;

                            if (lowerBodyState == LowerBodyState.AIRFIRE || lowerBodyState == LowerBodyState.AIRROLLINGFIRE)
                            {
                                TransitLowerBodyState(LowerBodyState.AIR);
                            }
                            else if (lowerBodyState == LowerBodyState.GROUND_FIRE)
                                TransitLowerBodyState(LowerBodyState.GROUND);
                            else if (lowerBodyState == LowerBodyState.FIRE && ground_boost_now)
                            {
                                TransitLowerBodyState(LowerBodyState.STEPGROUND);
                            }
                            else if (lowerBodyState == LowerBodyState.FIRE || lowerBodyState == LowerBodyState.ROLLINGFIRE)
                            {
                                TransitLowerBodyState(LowerBodyState.STAND);
                            }
                            else if (lowerBodyState == LowerBodyState.STEADYFIRE || lowerBodyState == LowerBodyState.AIRSTEADYFIRE)
                            {
                                if (Grounded)
                                    TransitLowerBodyState(LowerBodyState.STAND);
                                else
                                    TransitLowerBodyState(LowerBodyState.AIR);
                            }

                            if (twohanded)
                            {
                                _animator.CrossFadeInFixedTime(ChooseDualwieldStandMotion(), 0.5f, 2);
                                intend_animator_speed = 1.0f;
                            }
                        }
                    }

                    if (upperBodyState == UpperBodyState.FIRE && !rollingfire_followthrough)
                        AcceptRollingShoot();

                    if (robotParameter.itemFlag.HasFlag(ItemFlag.ChainFire) && upperBodyState == UpperBodyState.FIRE)
                    {
                        AcceptSubFire();
                    }

                    if (upperBodyState != UpperBodyState.STEADYFIRE)
                    {
                        AcceptSnipeShoot();
                        if (!AcceptDashSlash())
                            AcceptJumpSlash();
                    }

                    if (robotParameter.itemFlag.HasFlag(ItemFlag.IaiSlash) && upperBodyState == UpperBodyState.FIRE && !quickdraw_followthrough && !rollingfire_followthrough)
                    {
                        AcceptSlash();
                    }

                    aiming_begin_aiming_factor_current = rightWeapon.aiming_begin_aiming_factor;
                    aiming_angle_speed_current = rightWeapon.aiming_angle_speed;
                    current_aiming = true;
                    tracking_current = rightWeapon.tracking;
                }
                break;
            case UpperBodyState.SUBFIRE:
                {
                    miragecloud_invalid = true;

                    if (!fire_done)
                    {
                        if (event_subfired)
                        {
#if !ACCURATE_SEEK                        	
                            if (lockonState == LockonState.LOCKON)
#else                            
                            if (lockonState != LockonState.FREE)
#endif
                            {
                                shoulderWeapon.Target_Robot = Target_Robot;
                            }
                            else
                            {
                                shoulderWeapon.Target_Robot = null;
                                lockonState = LockonState.FREE;
                            }

                            shoulderWeapon_trigger_thisframe = true;
                            fire_done = true;
                            fire_followthrough = shoulderWeapon.fire_followthrough;
                        }
                    }
                    else
                    {
                        fire_followthrough--;

                        if (shoulderWeapon.canHold && (_input.subfire || (shoulderWeapon.trigger && shoulderWeapon.forceHold)))
                        {
                            shoulderWeapon_trigger_thisframe = true;
                            fire_followthrough = shoulderWeapon.fire_followthrough;
                        }
                        else
                        {
                        }

                        if (fire_followthrough <= 0)
                        {

                            upperBodyState = UpperBodyState.STAND;
                            if (lowerBodyState == LowerBodyState.AIRSUBFIRE)
                            {
                                TransitLowerBodyState(LowerBodyState.AIR);
                            }
                            else if (lowerBodyState == LowerBodyState.GROUND_SUBFIRE)
                                TransitLowerBodyState(LowerBodyState.GROUND);
                            else if (lowerBodyState == LowerBodyState.SUBFIRE && ground_boost_now)
                                TransitLowerBodyState(LowerBodyState.STEPGROUND);
                            else
                                TransitLowerBodyState(LowerBodyState.STAND);

                        }
                    }

                    if (shoulderWeapon.allrange)
                    {
                        _rarmaimweight = Mathf.Max(0.0f, _rarmaimweight - 0.04f);
                        _chestaimweight = Mathf.Max(0.0f, _chestaimweight - 0.04f);

                        //if (dualwielding)
                        _barmlayerweight = Mathf.Min(1.0f, _barmlayerweight + 0.08f);
                        //else
                        //    _barmlayerweight = Mathf.Max(0.0f, _barmlayerweight - 0.08f);

                        chest_no_aim_smooth = true;



                        if (Target_Robot != null)
                        {
                            float angle;

                            angle = Vector3.Angle(Target_Robot.GetCurrentTargetedPosition() - GetCenter(), transform.forward);

                            if (angle > 60)
                            {
                                _headaimweight = Mathf.Max(0.0f, _headaimweight - 0.1f);
                                head_no_aim_smooth = true;
                            }
                            else
                                _headaimweight = Mathf.Min(1.0f, _headaimweight + 0.1f);
                        }
                        else
                        {
                            _headaimweight = Mathf.Max(0.0f, _headaimweight - 0.1f);
                            head_no_aim_smooth = true;
                        }
                    }
                    else
                    {
                        _chestaimweight = Mathf.Min(1.0f, _chestaimweight + 0.08f);
                        chest_pitch_aim = true;
                        _headaimweight = 0.0f;
                        _rarmaimweight = Mathf.Max(0.0f, _rarmaimweight - 0.16f);
                        _barmlayerweight = Mathf.Min(1.0f, _barmlayerweight + 0.08f);
                    }

                    if (!AcceptDashSlash())
                        AcceptJumpSlash();

                    AcceptSnipeShoot();

                    chest_no_aim_smooth = true;

                    aiming_factor = animator.GetCurrentAnimatorStateInfo(2).normalizedTime;
                    aiming_begin_aiming_factor_current = shoulderWeapon.aiming_begin_aiming_factor;
                    aiming_angle_speed_current = shoulderWeapon.aiming_angle_speed;
                    current_aiming = true;
                    tracking_current = shoulderWeapon.tracking;
                }
                break;
            case UpperBodyState.HEAVYFIRE:
            case UpperBodyState.ROLLINGHEAVYFIRE:
            case UpperBodyState.STEADYHEAVYFIRE:
                {
                    miragecloud_invalid = true;

                    if (!fire_done)
                    {
                        bool shoot = false;

                        if (upperBodyState == UpperBodyState.ROLLINGHEAVYFIRE)
                        {
                            shoot = event_rollingfired || event_heavyfired;
                        }
                        else
                        {
                            shoot = event_heavyfired;
                        }

                        if (shoot)
                        {
                            fire_done = event_heavyfired;
#if !ACCURATE_SEEK                        	
                            if (lockonState == LockonState.LOCKON)
#else
                            if (lockonState != LockonState.FREE)
#endif
                            {
                                rightWeapon.Target_Robot = Target_Robot;
                            }
                            else
                            {
                                rightWeapon.Target_Robot = null;
                                if (!lockonmode)
                                    lockonState = LockonState.FREE;
                            }
                            //rightWeapon.trigger = true;
                            rightWeapon_trigger_thisframe = true;
                            switch (upperBodyState)
                            {
                                case UpperBodyState.STEADYHEAVYFIRE:
                                    rightWeapon.shotModifier = Weapon.ShotModifier.CHARGED;
                                    break;
                                case UpperBodyState.ROLLINGHEAVYFIRE:
                                    rightWeapon.shotModifier = Weapon.ShotModifier.BURST2;
                                    break;
                                default:
                                    rightWeapon.shotModifier = Weapon.ShotModifier.NORMAL;
                                    break;
                            }
                            
                            if(upperBodyState == UpperBodyState.ROLLINGHEAVYFIRE)
                            {
                                event_rollingfired = false;
                            }

                            if (upperBodyState == UpperBodyState.STEADYHEAVYFIRE)
                                fire_followthrough = 30;
                            else
                                fire_followthrough = rightWeapon.fire_followthrough;
                        }



                        if (upperBodyState == UpperBodyState.ROLLINGHEAVYFIRE)
                        {
                            aiming_factor = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;

                            // 同じ式でaimweight系の設定をしてる
                            float time = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                            float shooting_1st = Mathf.Abs(time - 0.3125f); // 20/64
                            float shooting_2nd = Mathf.Abs(time - 0.625f); // 40/64

                            float shooting = Mathf.Min(shooting_1st, shooting_2nd);

                            float f = Mathf.Clamp((1.0f - shooting * 8.0f), 0.0f, 1.0f);
                            rhandaimweight_thisframe = f;
                        }
                        else if (upperBodyState == UpperBodyState.STEADYHEAVYFIRE)
                        {
                            aiming_factor = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                            rhandaimweight_thisframe = Mathf.Clamp((aiming_factor - 0.0f) * 4.0f, 0.0f, 1.0f);
                        }
                        else
                        {
                            aiming_factor = animator.GetCurrentAnimatorStateInfo(2).normalizedTime;
                            rhandaimweight_thisframe = Mathf.Clamp((aiming_factor - 0.0f) * 4, 0.0f, 1.0f);
                        }
                    }
                    else
                    {
                        if (upperBodyState == UpperBodyState.ROLLINGHEAVYFIRE)
                        {
                            upperBodyState = UpperBodyState.HEAVYFIRE;

                            if (lowerBodyState == LowerBodyState.AIRROLLINGHEAVYFIRE)
                                TransitLowerBodyState(LowerBodyState.AIRHEAVYFIRE);
                            else
                                TransitLowerBodyState(LowerBodyState.HEAVYFIRE);

                            rollingfire_followthrough = true;
                        }

                        fire_followthrough--;

                        //if (rightWeapon.canHold)
                        // {
                        //    shoulderWeapon.trigger = _input.subfire;
                        //}
                        //else
                        {
                            //rightWeapon.trigger = false;
                        }

                        if (fire_followthrough <= 0)
                        {
                            upperBodyState = UpperBodyState.STAND;
                            if (lowerBodyState == LowerBodyState.AIRHEAVYFIRE)
                            {
                                TransitLowerBodyState(LowerBodyState.AIR);
                            }
                            else if (lowerBodyState == LowerBodyState.GROUND_HEAVYFIRE)
                                TransitLowerBodyState(LowerBodyState.GROUND);
                            else if (lowerBodyState == LowerBodyState.HEAVYFIRE && ground_boost_now)
                                TransitLowerBodyState(LowerBodyState.STEPGROUND);
                            else if (lowerBodyState == LowerBodyState.HEAVYFIRE)
                                TransitLowerBodyState(LowerBodyState.STAND);

                            if (lowerBodyState == LowerBodyState.STEADYHEAVYFIRE || lowerBodyState == LowerBodyState.AIRSTEADYHEAVYFIRE)
                            {
                                if (Grounded)
                                    TransitLowerBodyState(LowerBodyState.STAND);
                                else
                                    TransitLowerBodyState(LowerBodyState.AIR);
                            }

                            if (twohanded)
                            {
                                _animator.CrossFadeInFixedTime(ChooseDualwieldStandMotion(), 0.5f, 2);
                                intend_animator_speed = 1.0f;
                            }
                        }

                        aiming_factor = rhandaimweight_thisframe = 1.0f;

                    }

                    if (upperBodyState == UpperBodyState.HEAVYFIRE)
                    {
                        _headaimweight = Mathf.Min(1.0f, _headaimweight + 0.10f);
                        _rarmaimweight = 0.0f;
                        _chestaimweight = Mathf.Min(1.0f, _chestaimweight + 0.04f);
                        _barmlayerweight = Mathf.Min(1.0f, _barmlayerweight + 0.08f);
                    }
                    else if (upperBodyState == UpperBodyState.STEADYHEAVYFIRE)
                    {
                        _headaimweight = Mathf.Min(1.0f, _headaimweight + 0.10f);
                        _rarmaimweight = 0.0f;
                        _chestaimweight = Mathf.Min(1.0f, _chestaimweight + 0.04f);
                        _barmlayerweight = 0.0f;
                    }
                    else // upperBodyState == UpperBodyState.ROLLINGHEAVYFIRE
                    {
                        // 同じ式でrhandaimweight_thisframeの設定をしてる
                        float time = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                        float shooting_1st = Mathf.Abs(time - 0.3125f); // 20/64
                        float shooting_2nd = Mathf.Abs(time - 0.625f); // 40/64

                        float shooting = Mathf.Min(shooting_1st, shooting_2nd);

                        float f = Mathf.Clamp((1.0f - shooting * 8.0f), 0.0f, 1.0f);

                        _rarmaimweight = f;
                        _chestaimweight = f;
                        chest_no_aim_smooth = true;

                        _headaimweight = 0.0f;
                        _barmlayerweight = 0.0f;
                    }

                    chest_pitch_aim = true;

                    if (robotParameter.itemFlag.HasFlag(ItemFlag.ChainFire) && upperBodyState == UpperBodyState.HEAVYFIRE)
                    {
                        AcceptSubFire();
                    }

                    if (upperBodyState == UpperBodyState.HEAVYFIRE && !rollingfire_followthrough)
                        AcceptRollingShoot();

                    if (upperBodyState != UpperBodyState.STEADYHEAVYFIRE)
                        AcceptSnipeShoot();

                    if (robotParameter.itemFlag.HasFlag(ItemFlag.IaiSlash) && upperBodyState == UpperBodyState.HEAVYFIRE && !quickdraw_followthrough && !rollingfire_followthrough)
                    {
                        AcceptSlash();
                    }

                    if (!AcceptDashSlash())
                        AcceptJumpSlash();

                    aiming_begin_aiming_factor_current = rightWeapon.aiming_begin_aiming_factor;
                    aiming_angle_speed_current = rightWeapon.aiming_angle_speed;
                    current_aiming = true;
                    tracking_current = rightWeapon.tracking;
                }
                break;
            case UpperBodyState.STAND:
                {
                    massillusion_invalid = true;

                    if (!lockonmode)
                        lockonState = LockonState.FREE;

                    float angle = 180.0f;

                    if (Target_Robot != null)
                    {
                        angle = Vector3.Angle(Target_Robot.GetCurrentTargetedPosition() - GetCenter(), transform.forward);

                        if (angle > 60)
                        {
                            _headaimweight = Mathf.Max(0.0f, _headaimweight - 0.1f);
                            head_no_aim_smooth = true;
                        }
                        else
                            _headaimweight = Mathf.Min(1.0f, _headaimweight + 0.1f);
                    }
                    else
                    {
                        _headaimweight = Mathf.Max(0.0f, _headaimweight - 0.1f);
                        head_no_aim_smooth = true;
                    }

                    if (!AcceptRollingShoot())
                    {
                        if (!AcceptSnipeShoot())
                        {
                            AcceptMainFire(angle);
                        }

                    }

                    if (Sword != null)
                    {
                        if (AcceptDashSlash())
                        {

                        }
                        else if (AcceptJumpSlash())
                        {

                        }
                        else if (AcceptSweep())
                        {

                        }
                        else
                            AcceptSlash();

                    }

                    AcceptSubFire();

                    _rarmaimweight = Mathf.Max(0.0f, _rarmaimweight - 0.04f);
                    _chestaimweight = Mathf.Max(0.0f, _chestaimweight - 0.04f);

                    if (twohanded)
                        _barmlayerweight = Mathf.Min(1.0f, _barmlayerweight + 0.08f);
                    else
                        _barmlayerweight = Mathf.Max(0.0f, _barmlayerweight - 0.08f);

                    chest_no_aim_smooth = true;
                }
                break;
            case UpperBodyState.KNOCKBACK:
            case UpperBodyState.DOWN:
            case UpperBodyState.GETUP:
                miragecloud_invalid = true;
                massillusion_invalid = true;
                _chestaimweight = 0.0f;
                _headaimweight = 0.0f;
                _rarmaimweight = 0.0f;
                _barmlayerweight = 0.0f;
                if (!lockonmode)
                    lockonState = LockonState.FREE;
                break;
            case UpperBodyState.SLASH:
            case UpperBodyState.SLASH_DASH:
            case UpperBodyState.VOIDSHIFT:

                miragecloud_invalid = true;

                if (subState_Slash == SubState_Slash.DashSlash)
                    AcceptJumpSlash();

                AcceptSnipeShoot();

                if (subState_Slash == SubState_Slash.LowerSlash)
                {
                    _chestaimweight = 0.0f;
                    _headaimweight = 1.0f;
                    _rarmaimweight = 0.0f;
                    _barmlayerweight = 0.0f;
                }
                else
                {
                    _chestaimweight = 0.0f;
                    _headaimweight = 0.0f;
                    _rarmaimweight = Mathf.Max(0.0f, _rarmaimweight - 0.08f);
                    _barmlayerweight = Mathf.Max(0.0f, _barmlayerweight - 0.08f);
                }

                current_aiming = true;
                aiming_begin_aiming_factor_current = float.MaxValue;

                break;
            case UpperBodyState.JumpSlash_Jump:

                miragecloud_invalid = true;

                _chestaimweight = 0.0f;
                _headaimweight = 0.0f;
                _rarmaimweight = Mathf.Max(0.0f, _rarmaimweight - 0.08f);
                _barmlayerweight = 0.0f;
                AcceptSnipeShoot();
                current_aiming = true;
                aiming_begin_aiming_factor_current = float.MaxValue;
                break;
            case UpperBodyState.JumpSlash:
            case UpperBodyState.JumpSlash_Ground:
            case UpperBodyState.SWEEP:
                miragecloud_invalid = true;

                _chestaimweight = 0.0f;
                _headaimweight = 0.0f;
                _rarmaimweight = Mathf.Max(0.0f, _rarmaimweight - 0.08f);
                _barmlayerweight = 0.0f;
                AcceptSnipeShoot();
                current_aiming = true;
                aiming_begin_aiming_factor_current = float.MaxValue;
                break;
            default:
                _chestaimweight = 0.0f;
                _headaimweight = 0.0f;
                _rarmaimweight = Mathf.Max(0.0f, _rarmaimweight - 0.08f);
                _barmlayerweight = Mathf.Max(0.0f, _barmlayerweight - 0.08f);
                if (!lockonmode)
                    lockonState = LockonState.FREE;
                break;
        }

        headmultiAimConstraint.weight = _headaimweight;

        //headmultiAimConstraint.weight = 1.0f;

        Quaternion target_rot_head;
        Quaternion target_rot_chest;
        Quaternion target_rot_rhand;

        if (Target_Robot != null)
        {
            // キャラの処理順で狙いが1フレームずれる（公平性はともかく、ロックオンカーソルがずれる）
            // 問題の対処のため、一旦LateFixedUpdate()との二重処理にする

            if (is_player)
                uIController_Overlay.aiming = current_aiming;


            if (!fire_done || tracking_current)
            {
                Weapon using_weapon = null;

                if (upperBodyState == UpperBodyState.SUBFIRE)
                {
                    using_weapon = shoulderWeapon;
                }
                else
                {
                    using_weapon = rightWeapon;
                }


                if (aiming_factor < aiming_begin_aiming_factor_current)
                {
                    virtual_targeting_position_forBody = GetFinalTargetingPosition(Target_Robot, using_weapon);

                    //if (is_player)
                    //    uIController_Overlay.aim_fixed = true;
                }
                else
                {
                    Vector3 a = virtual_targeting_position_forBody - GetCenter();
                    Vector3 b = GetFinalTargetingPosition(Target_Robot, using_weapon) - GetCenter();

                    float angle = Vector3.Angle(a, b);

                    float aiming_angle_speed_effective = aiming_angle_speed_current;

                    aiming_angle_speed_effective += angle * 0.05f;

                    if (robotParameter.itemFlag.HasFlag(ItemFlag.TrackingSystem))
                        aiming_angle_speed_effective *= 2.0f;

                    if (angle < aiming_angle_speed_effective)
                    {
                        //if (is_player)
                        //    uIController_Overlay.aim_fixed = true;

                        virtual_targeting_position_forBody = GetCenter() + b;
                    }
                    else
                    {
                        //if (is_player)
                        //    uIController_Overlay.aim_fixed = false;

                        virtual_targeting_position_forBody = GetCenter() + Vector3.RotateTowards(a, b, aiming_angle_speed_effective * Mathf.Deg2Rad, float.MaxValue);
                    }
                }
            }

            target_rot_head = Process_Aiming_Head(true);
            target_rot_chest = Process_Aiming_Chest(true);
            target_rot_rhand = Process_Aiming_RHand(true);


        }
        else
        {
            if (is_player)
            {
                uIController_Overlay.aiming = false;
                //uIController_Overlay.aim_fixed = false;
            }

            target_rot_head = Process_Aiming_Head(false);
            target_rot_chest = Process_Aiming_Chest(false);
            target_rot_rhand = Process_Aiming_RHand(false);
        }

        //Quaternion thisframe_rot_head

        if (head_no_aim_smooth)
        {
            AimTargetRotation_Head = target_rot_head;
        }
        else
        {
            AimTargetRotation_Head = Quaternion.RotateTowards(AimTargetRotation_Head, target_rot_head, 4.0f);
            //= target_rot_head;
            //= Head.transform.rotation;
        }

        AimHelper_Head.transform.position = Head.transform.position + AimTargetRotation_Head * Vector3.forward * 3;


        if (chest_no_aim_smooth)
        {
            AimTargetRotation_Chest = target_rot_chest;
        }
        else
        {
            AimTargetRotation_Chest = Quaternion.RotateTowards(AimTargetRotation_Chest, target_rot_chest, 2.0f);
        }


        Vector3 chestAim_Dir = AimTargetRotation_Chest * Vector3.forward * 3;

        if (!chest_pitch_aim)
            chestAim_Dir.y = 0.0f;

        AimHelper_Chest.transform.position = Chest.transform.position + chestAim_Dir;

        chestmultiAimConstraint.weight = _chestaimweight;

        AimHelper_RHand.transform.position = RHand.transform.position + target_rot_rhand * Vector3.forward * 10.0f;

       
        rhandmultiAimConstraint.weight = rhandaimweight_thisframe;

        if (rightWeapon != null && rightWeapon.dualwielded)
        {
            lhandmultiAimConstraint.weight = rhandaimweight_thisframe;
            AimHelper_LHand.transform.position = LHand.transform.position + target_rot_rhand * Vector3.forward * 10.0f;
        }
        else
            lhandmultiAimConstraint.weight = 0.0f;

         overrideTransform.weight = _rarmaimweight;


        animator.SetLayerWeight(2, _barmlayerweight);

        if (!twohanded)
            animator.SetLayerWeight(1, _rarmaimweight);

        if (rightWeapon != null)
            rightWeapon.trigger = rightWeapon_trigger_thisframe;

        if (shoulderWeapon != null)
            shoulderWeapon.trigger = shoulderWeapon_trigger_thisframe;

        if (Sword != null)
            Sword.dir = transform.forward;

        bool passivemirage_thistime =
            (!miragecloud_invalid && robotParameter.itemFlag.HasFlag(ItemFlag.MirageCloud))
            || (!massillusion_invalid && robotParameter.itemFlag.HasFlag(ItemFlag.MassIllusion))
            ;

        if (passivemirage_thistime)
        {
            if (passiveMirage_interval <= 0)
            {
                StartMirage(15);
                passiveMirage_interval = 30;
            }
        }
        else
        {
            passiveMirage_interval = 30;
        }

        if (passiveMirage_interval > 0)
            passiveMirage_interval--;

        if (shoot_skill_energy < shoot_skill_energy_max)
            shoot_skill_energy++;

        if (shoot_skill_PanelItem != null)
        {
            if ((shoot_skill_energy / shoot_skill_Reload_Time) <= 0)
            {
                shoot_skill_PanelItem.ammoText.color = Color.red;
                shoot_skill_PanelItem.iconImage.color = Color.red;
            }
            else
            {
                shoot_skill_PanelItem.ammoText.color = Color.white;
                shoot_skill_PanelItem.iconImage.color = Color.white;
            }
        }

        if (slash_skill_energy < slash_skill_energy_max)
            slash_skill_energy++;

        if (slash_skill_PanelItem != null)
        {
            if ((slash_skill_energy / slash_skill_Reload_Time) <= 0)
            {
                slash_skill_PanelItem.ammoText.color = Color.red;
                slash_skill_PanelItem.iconImage.color = Color.red;
            }
            else
            {
                slash_skill_PanelItem.ammoText.color = Color.white;
                slash_skill_PanelItem.iconImage.color = Color.white;
            }
        }
    }
    Quaternion Process_Aiming_Head(bool aiming)
    {
        Quaternion result;

        if (aiming)
        {
            //result = Quaternion.LookRotation(Target_Robot.GetCenter() - GetCenter(), new Vector3(0.0f, 1.0f, 0.0f));
            result = Quaternion.LookRotation(Target_Robot.GetCurrentTargetedPosition() - GetCenter(), new Vector3(0.0f, 1.0f, 0.0f));
        }
        else
        {
            result = Head.transform.rotation;
        }

        return result;
    }

    Quaternion Process_Aiming_Chest(bool aiming)
    {
        Quaternion result;

        if (aiming)
        {
            Weapon using_weapon = null;

            if (upperBodyState == UpperBodyState.SUBFIRE)
            {
                using_weapon = shoulderWeapon;
            }
            else
            {
                using_weapon = rightWeapon;
            }

            if (using_weapon == null || using_weapon.trajectory != Weapon.Trajectory.Curved/* || (upperBodyState != UpperBodyState.HEAVYFIRE && upperBodyState != UpperBodyState.ROLLINGHEAVYFIRE && upperBodyState != UpperBodyState.STEADYHEAVYFIRE)*/)
            {
                if(using_weapon == rightWeapon)
                    result = Quaternion.LookRotation(GetFinalTargetingPosition(Target_Robot,using_weapon) - GetCenter(), new Vector3(0.0f, 1.0f, 0.0f));
                else
                    result = Quaternion.LookRotation(virtual_targeting_position_forBody - LShoulder.transform.position, new Vector3(0.0f, 1.0f, 0.0f));
            }
            else
            {
                Vector3 relative;

                if (using_weapon == rightWeapon)
                    relative = GetFinalTargetingPosition(Target_Robot, using_weapon) - GetCenter();
                else
                    relative = virtual_targeting_position_forBody - LShoulder.transform.position;

                float h = relative.y;

                relative.y = 0.0f;

                float v = rightWeapon.projectile_speed / Time.deltaTime;

                if (upperBodyState == UpperBodyState.STEADYHEAVYFIRE)
                    v *= 1.3f;

                float g = rightWeapon.projectile_gravity;
                float L = relative.magnitude;

                //float rad = Mathf.Asin(L * g / (v * v))/2;

                float a = g;
                float b = -2 * v * v / L;
                float c = 2 * h * v * v / L / L + g;

                float rad;

                if (b * b - 4 * a * c > 0.0f)
                    rad = Mathf.Atan((-b - Mathf.Sqrt(b * b - 4 * a * c)) / (2 * a));
                else
                    rad = Mathf.PI / 4.0f;

                relative.y = relative.magnitude * Mathf.Tan(rad);


                result = Quaternion.LookRotation(relative, new Vector3(0.0f, 1.0f, 0.0f));
            }

            if (gatling && upperBodyState != UpperBodyState.SUBFIRE)
            {
                result = result * Quaternion.Euler(0.0f, 20.0f, 0.0f);
            }
            else if (upperBodyState == UpperBodyState.HEAVYFIRE || upperBodyState == UpperBodyState.ROLLINGHEAVYFIRE)
            {
                result = result * Quaternion.Euler(0.0f, 30.0f, 0.0f);
            }
        }
        else
        {
            result = chest_hint.transform.rotation;
        }

        return result;
    }

    // 
    Quaternion Process_Aiming_RHand(bool aiming)
    {
        Quaternion result;

        if (aiming)
        {
            if (rightWeapon == null || rightWeapon.trajectory != Weapon.Trajectory.Curved/* || (upperBodyState != UpperBodyState.HEAVYFIRE && upperBodyState != UpperBodyState.ROLLINGHEAVYFIRE && upperBodyState != UpperBodyState.STEADYHEAVYFIRE)*/)
            {
                result = Quaternion.LookRotation(virtual_targeting_position_forBody - RHand.transform.position, new Vector3(0.0f, 1.0f, 0.0f));

                Quaternion q_aim_global = Quaternion.LookRotation(aiming_hint.transform.position - virtual_targeting_position_forBody, new Vector3(0.0f, 1.0f, 0.0f));
                overrideTransform.data.position = shoulder_hint.transform.position;
                overrideTransform.data.rotation = (q_aim_global * Quaternion.Euler(-90.0f, 0.0f, 0.0f)).eulerAngles;
            }
            else
            {
                Vector3 relative = virtual_targeting_position_forBody - RHand.transform.position;



                float h = relative.y;

                relative.y = 0.0f;

                float v = rightWeapon.projectile_speed / Time.deltaTime;

                if (upperBodyState == UpperBodyState.STEADYHEAVYFIRE)
                    v *= 1.3f;

                float g = rightWeapon.projectile_gravity;
                float L = relative.magnitude;

                //float rad = Mathf.Asin(L * g / (v * v))/2;

                float a = g;
                float b = -2 * v * v / L;
                float c = 2 * h * v * v / L / L + g;

                float rad;

                if (b * b - 4 * a * c > 0.0f)
                    rad = Mathf.Atan((-b - Mathf.Sqrt(b * b - 4 * a * c)) / (2 * a));
                else
                    rad = Mathf.PI / 4.0f;

                relative.y = relative.magnitude * Mathf.Tan(rad);

                result = Quaternion.LookRotation(relative, new Vector3(0.0f, 1.0f, 0.0f));

                Quaternion q_aim_global = Quaternion.LookRotation(-relative, new Vector3(0.0f, 1.0f, 0.0f));
                overrideTransform.data.position = shoulder_hint.transform.position;
                overrideTransform.data.rotation = (q_aim_global * Quaternion.Euler(-90.0f, 0.0f, 0.0f)).eulerAngles;
            }

            Quaternion oTR_q = Quaternion.Euler(overrideTransform.data.rotation);

            if (gatling)
            {
                overrideTransform.data.rotation = (oTR_q * Quaternion.Euler(0.0f, 0.0f, 20.0f)).eulerAngles;
            }
            else if (upperBodyState == UpperBodyState.HEAVYFIRE || upperBodyState == UpperBodyState.ROLLINGHEAVYFIRE)
            {
                overrideTransform.data.rotation = (oTR_q * Quaternion.Euler(0.0f, 0.0f, 30.0f)).eulerAngles;
            }
        }
        else
        {
            result = chest_hint.transform.rotation;

            Quaternion q_aim_global = Quaternion.LookRotation(-aiming_hint.transform.forward, new Vector3(0.0f, 1.0f, 0.0f));
            overrideTransform.data.position = shoulder_hint.transform.position;
            overrideTransform.data.rotation = (q_aim_global * Quaternion.Euler(-90.0f, 0.0f, 0.0f)).eulerAngles;
        }

        return result;
    }


    //return angle in range -180 to 180
    float origin = 0.0f;
    bool prev_boosting = false;

    public int mirage_time = 0;
    [SerializeField] AfterimageSample.AfterimageRenderer afterimageRenderer;
    [SerializeField] AfterimageSample.EnqueueAfterimage enqueueAfterimage;

    [SerializeField] AfterimageSample.AfterimageRenderer afterimageRenderer_VoidShift;
    [SerializeField] AfterimageSample.EnqueueAfterimage enqueueAfterimage_VoidShift;

    int passiveMirage_interval = 0;

    private Vector3 virtual_targeted_position;
    private Vector3 prev_virtual_targeted_position;

    private void LowerBodyMove()
    {
        float targetSpeed = 0.0f;
        bool boosting = false;

        bool regen_boost_now = false;

        

        if (hitstop_timer <= 0)
        {
            invulnerable = false;
            switch (lowerBodyState)
            {
                case LowerBodyState.STAND:
                case LowerBodyState.WALK:
                case LowerBodyState.AIR:
                case LowerBodyState.DASH:
                    {

                        if (lowerBodyState != LowerBodyState.AIR || _input.jump) //自由落下以外
                        {
                            // set target speed based on move speed, sprint speed and if sprint is pressed
                            if (lowerBodyState == LowerBodyState.AIR)
                                targetSpeed = robotParameter.AirMoveSpeed;
                            else if (lowerBodyState == LowerBodyState.DASH)
                                targetSpeed = robotParameter.AirDashSpeed;
                            else
                                targetSpeed = robotParameter.MoveSpeed;

                            // a simplistic acceleration and deceleration designed to be easy to remove, replace, or iterate upon

                            // note: Vector2's == operator uses approximation so is not floating point error prone, and is cheaper than magnitude
                            // if there is no input, set the target speed to 0
                            if (_input.move == Vector2.zero && lowerBodyState != LowerBodyState.DASH)
                            {
                                targetSpeed = 0.0f;

                                _animationBlend = Mathf.Max(_animationBlend - 0.015f, 0.0f);

                                if (_animationBlend < 0.01f) _animationBlend = 0f;
                            }
                            else
                            {
                                _animationBlend = Mathf.Min(_animationBlend + 0.015f, 1.0f);
                            }


                            // a reference to the players current horizontal velocity
                            float currentHorizontalSpeed = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude;

                            float speedOffset = 0.1f;
                            float inputMagnitude = _input.analogMovement ? _input.move.magnitude : 1f;

                            // accelerate or decelerate to target speed
                            if (currentHorizontalSpeed < targetSpeed - speedOffset ||
                                currentHorizontalSpeed > targetSpeed + speedOffset)
                            {
                                // creates curved result rather than a linear one giving a more organic speed change
                                // note T in Lerp is clamped, so we don't need to clamp our speed

                                if(lowerBodyState == LowerBodyState.DASH && currentHorizontalSpeed > targetSpeed + speedOffset
                                    && robotParameter.itemFlag.HasFlag(ItemFlag.AgileBooster))
                                    _speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude,
                                                Time.deltaTime * robotParameter.SpeedChangeRate*0.25f);
                                else
                                    _speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude,
                                                Time.deltaTime * robotParameter.SpeedChangeRate);

                                // round speed to 3 decimal places
                                _speed = Mathf.Round(_speed * 1000f) / 1000f;
                            }
                            else
                            {
                                _speed = targetSpeed;
                            }



                            // normalise input direction
                            Vector3 inputDirection = new Vector3(_input.move.x, 0.0f, _input.move.y).normalized;

                            // note: Vector2's != operator uses approximation so is not floating point error prone, and is cheaper than magnitude
                            // if there is a move input rotate player when the player is moving
                            if (_input.move != Vector2.zero)
                            {
                                _targetRotation = Mathf.Atan2(inputDirection.x, inputDirection.z) * Mathf.Rad2Deg +
                                                  _cinemachineTargetYaw;
                                //float rotation = Mathf.SmoothDampAngle(transform.eulerAngles.y, _targetRotation, ref _rotationVelocity,
                                //    RotationSmoothTime);

                                float rotation = Mathf.MoveTowardsAngle(transform.eulerAngles.y, _targetRotation, lowerBodyState == LowerBodyState.DASH ? robotParameter.DashRotateSpeed : robotParameter.RotateSpeed);

                                // rotate to face input direction relative to camera position
                                transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);
                            }
                        }
                        else //自由落下
                        {
                            // a reference to the players current horizontal velocity
                            float currentHorizontalSpeed = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude;
                            float speedOffset = 0.1f;

                            targetSpeed = robotParameter.AirMoveSpeed;

                            // accelerate or decelerate to target speed
                            if (
                                //currentHorizontalSpeed < targetSpeed - speedOffset ||
                                currentHorizontalSpeed > targetSpeed + speedOffset
                                )
                            {
                                // creates curved result rather than a linear one giving a more organic speed change
                                // note T in Lerp is clamped, so we don't need to clamp our speed
                                _speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed,
                                    Time.deltaTime * robotParameter.SpeedChangeRate);

                                // round speed to 3 decimal places
                                _speed = Mathf.Round(_speed * 1000f) / 1000f;
                            }
                        }


                        switch (lowerBodyState)
                        {
                            case LowerBodyState.STAND:
                                if (_input.move != Vector2.zero)
                                {
                                    lowerBodyState = LowerBodyState.WALK;
                                    _animator.CrossFadeInFixedTime(_animIDWalk, 0.5f, 0);
                                }

                                break;
                            case LowerBodyState.WALK:
                                if (_input.move == Vector2.zero)
                                {
                                    TransitLowerBodyState(LowerBodyState.STAND);
                                }
                                break;
                        }

                        if (lowerBodyState == LowerBodyState.STAND || lowerBodyState == LowerBodyState.WALK)
                        {



                            if (_input.jump)
                            {
                                event_jumped = false;
                                lowerBodyState = LowerBodyState.JUMP;
                                _animator.CrossFadeInFixedTime(_animIDJump, 0.5f, 0);
                            }
                            else
                            {
                                AcceptStep(false);

                            }

                            regen_boost_now = true;
                        }

                        if (lowerBodyState == LowerBodyState.AIR)
                        {
                            bool inputing_boost = false;

                            if (robotParameter.itemFlag.HasFlag(ItemFlag.RunningTakeOff) && _verticalVelocity > robotParameter.AscendingVelocity)
                            {
                                //重力で減速するのでそれを待つようにした
                                //_verticalVelocity -= robotParameter.AscendingAccelerate; 

                                boosting = true;
                            }
                            else
                            {
                                if (_input.jump)
                                {
                                    if (ConsumeBoost(4))
                                    {
                                        _verticalVelocity = Mathf.Min(_verticalVelocity + robotParameter.AscendingAccelerate, robotParameter.AscendingVelocity);
                                        boosting = true;
                                        inputing_boost = true;
                                    }
                                }
                            }

                            if (!inputing_boost)
                            {
                                if (robotParameter.itemFlag.HasFlag(ItemFlag.FlightUnit))
                                    regen_boost_now = true;

                                AcceptDash(false);
                            }
                            _animator.SetFloat(_animIDVerticalSpeed, _verticalVelocity);
                        }
                        else if (lowerBodyState == LowerBodyState.DASH)
                        {
                            _verticalVelocity = 0.0f;

                            bool boost_remain;
                            bool force_boost = false;

                            if (nextdrive && upperBodyState == UpperBodyState.FIRE && (!fire_done || rightWeapon.canHold))
                            {
                                stepremain = 30;
                                force_boost = true;

                                if (nextdrive_free_boost > 0)
                                {
                                    boost_remain = true;
                                    nextdrive_free_boost--;
                                }
                                else
                                    boost_remain = ConsumeBoost(4);
                            }
                            else if (nextdrive && stepremain > 0)
                            {
                                stepremain--;
                                force_boost = true;

                                if (nextdrive_free_boost > 0)
                                {
                                    boost_remain = true;
                                    nextdrive_free_boost--;
                                }
                                else
                                    boost_remain = ConsumeBoost(4);
                            }
                            else
                                boost_remain = ConsumeBoost(4);
                       
                            if (
                                ((!_input.sprint && !_input.sprint_once && !force_boost)/*_input.move == Vector2.zero*/ || _input.jump || !boost_remain) && event_dashed
                                )
                            {
                                TransitLowerBodyState(LowerBodyState.AIR);
                            }
                            else
                            {
                                boosting = true;
                            }

                            if (robotParameter.itemFlag.HasFlag(ItemFlag.NextDrive) && !prev_sprint)
                                AcceptDash(false);
                        }
                        
                        if(lowerBodyState != LowerBodyState.DASH)
                            JumpAndGravity();

                        GroundedCheck();
                    }
                    break;
                case LowerBodyState.FIRE:
                case LowerBodyState.AIRFIRE:
                case LowerBodyState.SUBFIRE:
                case LowerBodyState.AIRSUBFIRE:
                case LowerBodyState.HEAVYFIRE:
                case LowerBodyState.AIRHEAVYFIRE:
                case LowerBodyState.ROLLINGFIRE:
                case LowerBodyState.AIRROLLINGFIRE:
                case LowerBodyState.ROLLINGHEAVYFIRE:
                case LowerBodyState.AIRROLLINGHEAVYFIRE:
                case LowerBodyState.STEADYFIRE:
                case LowerBodyState.AIRSTEADYFIRE:
                case LowerBodyState.STEADYHEAVYFIRE:
                case LowerBodyState.AIRSTEADYHEAVYFIRE:
                    {
                        // a reference to the players current horizontal velocity
                        float currentHorizontalSpeed = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude;

                        float speedOffset = 0.1f;
                        float inputMagnitude = 1f;


                        targetSpeed = 0.0f;

                        _animationBlend = Mathf.Max(_animationBlend - 0.015f, 0.0f);

                        if (_animationBlend < 0.01f) _animationBlend = 0f;

                        // 滑り撃ちのときは、LowerBodyMove()末尾の別個処理でやってる
                        if (!backblast_processed &&
                            !( (robotParameter.itemFlag.HasFlag(ItemFlag.Hovercraft) || ground_boost_now) && (lowerBodyState == LowerBodyState.HEAVYFIRE || lowerBodyState == LowerBodyState.ROLLINGHEAVYFIRE
                            || lowerBodyState == LowerBodyState.STEADYHEAVYFIRE)))
                        {
                            if (lowerBodyState == LowerBodyState.AIRHEAVYFIRE || lowerBodyState == LowerBodyState.HEAVYFIRE
                                || lowerBodyState == LowerBodyState.AIRSTEADYHEAVYFIRE || lowerBodyState == LowerBodyState.STEADYHEAVYFIRE)
                            {
                                Vector3 backBlastDir = -(rightWeapon.gameObject.transform.rotation * (Vector3.forward));

                                Vector3 backBlackDir_Horizontal = new Vector3(backBlastDir.x, 0.0f, backBlastDir.z);

                                currentHorizontalSpeed += 50.0f * backBlackDir_Horizontal.magnitude;

                                if (lowerBodyState == LowerBodyState.AIRHEAVYFIRE || lowerBodyState == LowerBodyState.AIRSTEADYHEAVYFIRE)
                                {
                                    _verticalVelocity += 50.0f * backBlastDir.y;
                                }

                                backblast_processed = true;
                            }
                        }



                        if (lowerBodyState == LowerBodyState.ROLLINGFIRE || lowerBodyState == LowerBodyState.AIRROLLINGFIRE
                            || lowerBodyState == LowerBodyState.ROLLINGHEAVYFIRE || lowerBodyState == LowerBodyState.AIRROLLINGHEAVYFIRE
                            )
                        {
                            _verticalVelocity = 0.0f;
                            //if (robotParameter.itemFlag.HasFlag(ItemFlag.QuickDraw))

                            if (rightWeapon.carrying)
                            {
                                float f = Mathf.Repeat(animator.GetCurrentAnimatorStateInfo(0).normalizedTime * 2.0f, 1.0f);

                                if (animator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1.0f)
                                    f = 1.0f;

                                _speed = robotParameter.StepSpeed * 3.0f * (1.0f - f);
                            }
                            else if(lowerBodyState == LowerBodyState.ROLLINGHEAVYFIRE || lowerBodyState == LowerBodyState.AIRROLLINGHEAVYFIRE)
                            {
                                float f = Mathf.Repeat(animator.GetCurrentAnimatorStateInfo(0).normalizedTime * 3.2f, 1.0f);

                                if (animator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 0.3125f * 2.0f)
                                    f = 1.0f;

                                _speed = robotParameter.StepSpeed * 3.0f * (1.0f - f);
                            }
                            else
                                _speed = robotParameter.StepSpeed * 3.0f * (1.0f - animator.GetCurrentAnimatorStateInfo(0).normalizedTime);
                            //else
                            //    _speed = robotParameter.StepSpeed;
                        }
                        else
                        {
                            float brakefactor = 1.0f;
                            if (lowerBodyState == LowerBodyState.AIRHEAVYFIRE || lowerBodyState == LowerBodyState.AIRSTEADYHEAVYFIRE)
                            {
                                brakefactor = 0.25f;
                            }
                            else if (lowerBodyState == LowerBodyState.STEADYHEAVYFIRE)
                            {
                                brakefactor = 0.5f;
                            }
                          
                            // accelerate or decelerate to target speed
                            if (currentHorizontalSpeed < targetSpeed - speedOffset ||
                                currentHorizontalSpeed > targetSpeed + speedOffset)
                            {
                                // creates curved result rather than a linear one giving a more organic speed change
                                // note T in Lerp is clamped, so we don't need to clamp our speed
                                _speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude,
                                    Time.deltaTime * robotParameter.SpeedChangeRate * brakefactor);

                                // round speed to 3 decimal places
                                _speed = Mathf.Round(_speed * 1000f) / 1000f;
                            }
                            else
                            {
                                _speed = targetSpeed;
                            }

                            if (robotParameter.itemFlag.HasFlag(ItemFlag.FlightUnit) &&
                                !(lowerBodyState == LowerBodyState.AIRSTEADYFIRE || lowerBodyState == LowerBodyState.AIRSTEADYHEAVYFIRE
                                || lowerBodyState == LowerBodyState.STEADYFIRE || lowerBodyState == LowerBodyState.STEADYHEAVYFIRE))
                            {
                                if (_input.jump)
                                {
                                    if (ConsumeBoost(4))
                                    {
                                        _verticalVelocity = Mathf.Min(_verticalVelocity + robotParameter.AscendingAccelerate, robotParameter.AscendingVelocity);
                                        boosting = true;
                                    }
                                }
                            }
                        }

                        if (Target_Robot != null)
                        {
                            Vector3 target_dir = virtual_targeting_position_forBody - GetCenter();

                            _targetRotation = Mathf.Atan2(target_dir.x, target_dir.z) * Mathf.Rad2Deg;

                            float rotation;
                         
                            
                            // ローリングショット時は、平行移動としてさらに関数末尾で処理してる
                            if (lowerBodyState == LowerBodyState.ROLLINGFIRE || lowerBodyState == LowerBodyState.AIRROLLINGFIRE
                                || lowerBodyState == LowerBodyState.ROLLINGHEAVYFIRE || lowerBodyState == LowerBodyState.AIRROLLINGHEAVYFIRE)
                            {
                                rotation = _targetRotation;

                                Quaternion look = Quaternion.LookRotation(target_dir, Vector3.up);

                                float rotation_pitch;

                                if (lowerBodyState == LowerBodyState.ROLLINGHEAVYFIRE || lowerBodyState == LowerBodyState.AIRROLLINGHEAVYFIRE
                                    || carrying_weapon)
                                {
                                    rotation_pitch = 0.0f;
                                }
                                else
                                {
                                    rotation_pitch = Mathf.Clamp(Mathf.DeltaAngle(0.0f, look.eulerAngles.x), -seedSlash_PitchLimit, seedSlash_PitchLimit);
                                }

                                // rotate to face input direction relative to camera position
                                transform.rotation = Quaternion.Euler(rotation_pitch, rotation, 0.0f);
                            }
                            else
                            {
                                if (!((lowerBodyState == LowerBodyState.SUBFIRE || lowerBodyState == LowerBodyState.AIRSUBFIRE) && shoulderWeapon.allrange))
                                {
                                    if (lowerBodyState == LowerBodyState.FIRE || lowerBodyState == LowerBodyState.AIRFIRE)
                                        rotation = Mathf.MoveTowardsAngle(transform.eulerAngles.y, _targetRotation, robotParameter.RotateSpeed * 2 * firing_multiplier);
                                    else
                                        rotation = Mathf.MoveTowardsAngle(transform.eulerAngles.y, _targetRotation, robotParameter.RotateSpeed * 4);
                                }
                                else
                                    rotation = transform.eulerAngles.y;

                                // rotate to face input direction relative to camera position
                                transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);
                            }
                        }

                        if (lowerBodyState == LowerBodyState.AIRFIRE)
                            animator.SetFloat(_animIDVerticalSpeed, _verticalVelocity);

                        if (lowerBodyState == LowerBodyState.FIRE || lowerBodyState == LowerBodyState.SUBFIRE || lowerBodyState == LowerBodyState.HEAVYFIRE
                            || lowerBodyState == LowerBodyState.ROLLINGFIRE || lowerBodyState == LowerBodyState.ROLLINGHEAVYFIRE)
                        {
                            if(!ground_boost_now)
                                regen_boost_now = true;
                        }

                        if (lowerBodyState == LowerBodyState.AIRFIRE || lowerBodyState == LowerBodyState.AIRHEAVYFIRE || lowerBodyState == LowerBodyState.AIRSUBFIRE
                            || lowerBodyState == LowerBodyState.AIRROLLINGFIRE || lowerBodyState == LowerBodyState.AIRROLLINGHEAVYFIRE
                            || lowerBodyState == LowerBodyState.AIRSTEADYFIRE || lowerBodyState == LowerBodyState.AIRSTEADYHEAVYFIRE
                            )
                        {
                            if (robotParameter.itemFlag.HasFlag(ItemFlag.NextDrive))
                                AcceptDash(true);

                            if (robotParameter.itemFlag.HasFlag(ItemFlag.FlightUnit))
                                regen_boost_now = true;
                        }
                        else
                        {
                            if (robotParameter.itemFlag.HasFlag(ItemFlag.ExtremeSlide) && !prev_sprint)
                                AcceptStep(true);
                        }

                        if( lowerBodyState == LowerBodyState.AIRHEAVYFIRE && !fire_done)
                        {
                            _verticalVelocity = 0.0f;
                        }
                        else if(lowerBodyState == LowerBodyState.AIRSTEADYFIRE || lowerBodyState == LowerBodyState.AIRSTEADYHEAVYFIRE)
                        {
                            _verticalVelocity = 0.0f;
                            boosting = true;
                            ConsumeBoost(2);
                        }
                        else if (lowerBodyState != LowerBodyState.AIRROLLINGFIRE && lowerBodyState != LowerBodyState.AIRROLLINGHEAVYFIRE)
                        {
                            JumpAndGravity();
                            GroundedCheck();
                        }
                    }
                    break;
                case LowerBodyState.GROUND:
                case LowerBodyState.GROUND_FIRE:
                case LowerBodyState.GROUND_SUBFIRE:
                case LowerBodyState.GROUND_HEAVYFIRE:
                case LowerBodyState.JUMP:
                case LowerBodyState.DOWN:
                case LowerBodyState.GETUP:
                case LowerBodyState.STEPGROUND:
                case LowerBodyState.JumpSlash_Jump:
                case LowerBodyState.JumpSlash_Ground:
                    {
                        targetSpeed = 0.0f;

                        _animationBlend = 0.0f;





                        switch (lowerBodyState)
                        {


                            case LowerBodyState.GROUND:
                                {
                                    _speed = 0.0f;
                                    if (event_grounded)
                                    {
                                        TransitLowerBodyState(LowerBodyState.STAND);
                                    }
                                }
                                break;
                            case LowerBodyState.GROUND_FIRE:
                                {
                                    _speed = 0.0f;
                                    if (event_grounded)
                                    {
                                        TransitLowerBodyState(LowerBodyState.FIRE);
                                    }
                                }
                                break;
                            case LowerBodyState.GROUND_SUBFIRE:
                                {
                                    _speed = 0.0f;
                                    if (event_grounded)
                                    {
                                        TransitLowerBodyState(LowerBodyState.SUBFIRE);
                                    }
                                }
                                break;
                            case LowerBodyState.GROUND_HEAVYFIRE:
                                {
                                    backblast_processed = true; // 着地硬直中に撃って、終わった瞬間に反動が始まるのを防止
                                    _speed = 0.0f;
                                    if (event_grounded)
                                    {
                                        TransitLowerBodyState(LowerBodyState.HEAVYFIRE);
                                    }
                                }
                                break;

                            case LowerBodyState.STEPGROUND:
                            case LowerBodyState.JumpSlash_Ground:
                                {
                                    _speed = 0.0f;

                                    if (robotParameter.itemFlag.HasFlag(ItemFlag.RunningTakeOff) && lowerBodyState == LowerBodyState.STEPGROUND)
                                    {
                                        if (_input.jump && ConsumeBoost(80))
                                        {
                                            TransitLowerBodyState(LowerBodyState.AIR);
                                            _verticalVelocity = robotParameter.AscendingVelocity * 1.5f;

                                            _controller.Move(new Vector3(0.0f, 0.1f, 0.0f));

                                            StartMirage(10);
                                        }
                                    }

                                    if (robotParameter.itemFlag.HasFlag(ItemFlag.ExtremeSlide) && !prev_sprint)
                                        AcceptStep(true);

                                    if (event_grounded)
                                    {
                                        if (lowerBodyState == LowerBodyState.JumpSlash_Ground)
                                        {
                                            Sword.emitting = false;
                                        }

                                        TransitLowerBodyState(LowerBodyState.STAND);
                                    }
                                }
                                break;

                            case LowerBodyState.JUMP:
                                {
                                    _speed = 0.0f;
                                    if (event_jumped)
                                    {
                                        TransitLowerBodyState(LowerBodyState.AIR);
                                        _verticalVelocity = robotParameter.AscendingVelocity;

                                        _controller.Move(new Vector3(0.0f, 0.1f, 0.0f));
                                    }
                                }
                                break;
                            case LowerBodyState.JumpSlash_Jump:
                                {
                                    _speed = 0.0f;
                                    if (event_jumped)
                                    {
                                        lowerBodyState = LowerBodyState.JumpSlash;
                                        upperBodyState = UpperBodyState.JumpSlash;
                                        intend_animator_speed = 1.0f;
                                        event_slash = false;
                                        event_acceptnextslash = false;
                                        combo_reserved = false;
                                        Sword.slashing = false;
                                        slash_followthrough = -1;
                                        slash_count = 0;
                                        Sword.damage = Sword.slashMotionInfo[SubState_Slash.JumpSlash].damage[slash_count];
                                        Sword.knockBackType = KnockBackType_Deal.Finish;
                                        //stepremain = Sword.motionProperty[LowerBodyState.JumpSlash_Jump].DashLength;

                                        //_animator.CrossFadeInFixedTime(_animIDAir, 0.5f, 0);
                                        //_animator.CrossFadeInFixedTime(Sword.slashMotionInfo[LowerBodyState.JumpSlash]._animID[slash_count], 0.0f, 2);
                                        _animator.CrossFadeInFixedTime(Sword.slashMotionInfo[SubState_Slash.JumpSlash]._animID[slash_count], 0.0f, 0);
                                        //_animator.SetLayerWeight(2, 1.0f);
                                        _animator.SetFloat("SlashSpeed", 0.0f);
                                        audioSource.PlayOneShot(audioClip_Swing);

                                        _verticalVelocity = InitialVerticalSpeed_JumpSlash;
                                        //_verticalVelocity = Sword.motionProperty[LowerBodyState.JumpSlash_Jump].DashSpeed;

                                        //if (robotParameter.itemFlag.HasFlag(ItemFlag.InfightBoost))
                                        //    _verticalVelocity *= 1.5f;

                                        _controller.Move(new Vector3(0.0f, 0.1f, 0.0f));
                                    }
                                    if (robotParameter.itemFlag.HasFlag(ItemFlag.AssaultArmor))
                                        invulnerable = true;
                                }
                                break;

                            case LowerBodyState.DOWN:
                                {

                                    if (event_downed && Grounded)
                                    {

                                        //_input.down = false;
                                        lowerBodyState = LowerBodyState.GETUP;
                                        upperBodyState = UpperBodyState.GETUP;
                                        _animator.Play(_animIDGetup, 0, 0);

                                        intend_animator_speed = 0.5f;

                                        event_getup = false;
                                        origin = transform.position.y;
                                        _verticalVelocity = 0.0f;
                                    }

                                    JumpAndGravity();
                                    GroundedCheck();
                                    regen_boost_now = true;
                                }
                                break;

                            case LowerBodyState.GETUP:
                                {
                                    _speed = 0.0f;
                                    if (event_getup)
                                    {
                                        TransitLowerBodyState(LowerBodyState.STAND);
                                        intend_animator_speed = 1.0f;
                                    }
                                    else
                                    {
                                        AnimatorStateInfo animeStateInfo = _animator.GetCurrentAnimatorStateInfo(0);

                                        float prevheight = _controller.height;

                                        float newheight = _controller.height = min_controller_height + animeStateInfo.normalizedTime * (org_controller_height - min_controller_height);


                                        _verticalVelocity = (newheight - prevheight) / Time.deltaTime / 2;
                                    }
                                    regen_boost_now = true;
                                }
                                break;
                        }

                        break;
                    }
                case LowerBodyState.AIRROTATE:
                    {
                        _verticalVelocity = 0.0f;
                        _speed = 0.0f;
                        // normalise input direction

                        // これを有効化すると、ダッシュ準備中に向きを修正できるようになるが、
                        // 代わりに修正し続けてのホバリングができるようになってしまう。
                        /*   Vector3 inputDirection = new Vector3(_input.move.x, 0.0f, _input.move.y).normalized;

                        // note: Vector2's != operator uses approximation so is not floating point error prone, and is cheaper than magnitude
                        // if there is a move input rotate player when the player is moving
                        if (_input.move != Vector2.zero)
                        {
                            _targetRotation = Mathf.Atan2(inputDirection.x, inputDirection.z) * Mathf.Rad2Deg +
                                              _cinemachineTargetYaw;
                            //float rotation = Mathf.SmoothDampAngle(transform.eulerAngles.y, _targetRotation, ref _rotationVelocity,
                            //    RotationSmoothTime);
                        }
                        else
                        {
                            _targetRotation = transform.eulerAngles.y;
                        }*/
                        float rotation = Mathf.MoveTowardsAngle(transform.eulerAngles.y, _targetRotation, robotParameter.itemFlag.HasFlag(ItemFlag.NextDrive) ? 360.0f : robotParameter.AirDashRotateSpeed);

                        // rotate to face input direction relative to camera position
                        transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);


                        float degree = Mathf.DeltaAngle(transform.eulerAngles.y, _targetRotation);

                        if (degree < robotParameter.RotateSpeed && degree > -robotParameter.RotateSpeed)
                        {
                            lowerBodyState = LowerBodyState.DASH;
                            _animator.CrossFadeInFixedTime(_animIDDash, 0.25f, 0);
                            event_dashed = false;

                            if (robotParameter.itemFlag.HasFlag(ItemFlag.AgileBooster))
                            {
                                _speed = robotParameter.AirDashSpeed * 2;
                            }
                            //旧エアロジャマー
                            //if (robotParameter.itemFlag.HasFlag(ItemFlag.AeroJammer))
                            //{
                            //    StartMirage(10);
                            //}
                        }
                    }
                    break;
                case LowerBodyState.STEP:
                    {
                        // a reference to the players current horizontal velocity
                        float currentHorizontalSpeed = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude;

                        float speedOffset = 0.1f;
                        float inputMagnitude = _input.analogMovement ? _input.move.magnitude : 1f;
                        float speedChangeRate_thisTime;

                        if (extreme_slide_now && !ground_boost_now)
                        {
                            //targetSpeed = Mathf.Lerp(0.0f, robotParameter.StepSpeed, ((float)stepremain) / robotParameter.StepLimit);
                            targetSpeed = 0.0f;
                            if (robotParameter.itemFlag.HasFlag(ItemFlag.AgileBooster))
                                speedChangeRate_thisTime = robotParameter.SpeedChangeRate * 0.40f;
                            else
                                speedChangeRate_thisTime = robotParameter.SpeedChangeRate * 0.30f;
                        }
                        else
                        {
                            targetSpeed = robotParameter.StepSpeed;

                            if (robotParameter.itemFlag.HasFlag(ItemFlag.AgileBooster))
                                speedChangeRate_thisTime = robotParameter.SpeedChangeRate * 0.5f;
                            else
                                speedChangeRate_thisTime = robotParameter.SpeedChangeRate;
                        }

             

                        // accelerate or decelerate to target speed
                        if (currentHorizontalSpeed < targetSpeed - speedOffset ||
                            currentHorizontalSpeed > targetSpeed + speedOffset)
                        {
                            _speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude,
                                Time.deltaTime * speedChangeRate_thisTime);

                            // round speed to 3 decimal places
                            _speed = Mathf.Round(_speed * 1000f) / 1000f;
                        }
                        else
                        {
                            _speed = targetSpeed;
                        }

                        _animationBlend = 0.0f;

                        stepremain--;

                        if (step_boost)
                            boosting = true;

                        if (event_stepped)
                        {


                            bool stop = false;

                            if (!_input.sprint && !_input.sprint_once && !(extreme_slide_now && !ground_boost_now))
                                stop = true;
                            else
                            {
                                if (stepremain <= 0)
                                {
                                    if (robotParameter.itemFlag.HasFlag(ItemFlag.GroundBoost) && ConsumeBoost(4))
                                    {
                                        ground_boost_now = true;
                                        boosting = true;
                                    }
                                    else
                                        stop = true;
                                }
                            }

                            if (stop)
                                TransitLowerBodyState(LowerBodyState.STEPGROUND);
                            else
                            {
                                if (robotParameter.itemFlag.HasFlag(ItemFlag.ExtremeSlide) && !prev_sprint)
                                    AcceptStep(true);

                                if (ground_boost_now)
                                {
                                    // normalise input direction
                                    Vector3 inputDirection = new Vector3(_input.move.x, 0.0f, _input.move.y).normalized;

                                    if (inputDirection != Vector3.zero)
                                    {
                                        StepDirection stepDirection_old = stepDirection;

                                        stepDirection = determineStepDirection(inputDirection);

                                        if (stepDirection != stepDirection_old)
                                        {
                                            float steptargetdegree = degreeFromStepDirection(stepDirection) + _cinemachineTargetYaw;
                                            float stepmotiondegree = Mathf.Repeat(steptargetdegree - transform.eulerAngles.y + 180.0f, 360.0f) - 180.0f;

                                            if (stepmotiondegree <= 46.0f && stepmotiondegree >= -46.0f)
                                                stepMotion = StepMotion.FORWARD;
                                            else if (stepmotiondegree > -134.0f && stepmotiondegree < -46.0f)
                                                stepMotion = StepMotion.LEFT;
                                            else if (stepmotiondegree < 134.0f && stepmotiondegree > 46.0f)
                                                stepMotion = StepMotion.RIGHT;
                                            else// if (stepmotiondegree >= 135.0f || stepmotiondegree <= -135.0f)
                                                stepMotion = StepMotion.BACKWARD;

                                            //event_stepbegin = false;
                                            //event_stepped = false;

                                            switch (stepMotion)
                                            {
                                                case StepMotion.LEFT:
                                                    _animator.CrossFadeInFixedTime(_animIDStep_Left, 0.25f, 0);
                                                    steptargetrotation = steptargetdegree + 90.0f;
                                                    break;
                                                case StepMotion.BACKWARD:
                                                    _animator.CrossFadeInFixedTime(_animIDStep_Back, 0.25f, 0);
                                                    steptargetrotation = steptargetdegree + 180.0f;
                                                    break;
                                                case StepMotion.RIGHT:
                                                    _animator.CrossFadeInFixedTime(_animIDStep_Right, 0.25f, 0);
                                                    steptargetrotation = steptargetdegree - 90.0f;
                                                    break;
                                                default:
                                                    //case StepMotion.FORWARD:
                                                    _animator.CrossFadeInFixedTime(_animIDStep_Front, 0.25f, 0);
                                                    steptargetrotation = steptargetdegree;
                                                    break;
                                            }

                                            //transform.rotation = Quaternion.Euler(0.0f, steptargetrotation, 0.0f); ;
                                        }
                                    }
                                }
                            }
                        }
                    }
                    break;
                case LowerBodyState.SLASH_DASH:
                case LowerBodyState.VOIDSHIFT:
                    {
                        float rotatespeed;

                        if (subState_Slash == SubState_Slash.DashSlash && !event_swing)
                        {
                            _speed = targetSpeed = 0.0f;
                        }
                        else
                        {
                            if (lowerBodyState == LowerBodyState.VOIDSHIFT)
                                _speed = targetSpeed = voidshift_speed;
                            else
                            {
                                _speed = targetSpeed = Sword.motionProperty[subState_Slash].DashSpeed;

                                if (robotParameter.itemFlag.HasFlag(ItemFlag.InfightBoost) && subState_Slash != SubState_Slash.DashSlash)
                                {
                                    _speed *= 1.5f;
                                    targetSpeed *= 1.5f;
                                }
                            }
                        }

                        if (subState_Slash == SubState_Slash.DashSlash && event_swing)
                        {
                            intend_animator_speed = 0.0f;
                        }

                        rotatespeed = Sword.motionProperty[subState_Slash].RotateSpeed;

                        if (robotParameter.itemFlag.HasFlag(ItemFlag.InfightBoost) && subState_Slash != SubState_Slash.DashSlash)
                        {
                            rotatespeed *= 1.5f;
                        }

                        _animationBlend = 0.0f;


                        if (dicSubStateSlashType[subState_Slash] == SubState_SlashType.AIR)
                        {
                            boosting = true;
                        }



                        if (Target_Robot != null)
                        {
                            if (Sword.dashslash_cutthrough && subState_Slash == SubState_Slash.DashSlash)
                            {

                                Vector3 targetOffset = dashslash_offset;

                                Vector3 targetPos = GetFinalTargetingPosition(Target_Robot,null) + targetOffset.normalized * (Sword.motionProperty[subState_Slash].SlashDistance * transform.lossyScale.x * 0.75f);

                                Vector3 targetDirection = (targetPos - GetCenter()).normalized;

                                _targetRotation = Mathf.Atan2(targetDirection.x, targetDirection.z) * Mathf.Rad2Deg;

                                float rotation = Mathf.MoveTowardsAngle(transform.eulerAngles.y, _targetRotation, rotatespeed);

                                // rotate to face input direction relative to camera position
                                transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);

                            }
                            else if(subState_Slash == SubState_Slash.AirSlashSeed || subState_Slash == SubState_Slash.SlideSlashSeed)
                            {
                                Vector3 target_dir = GetFinalTargetingPosition(Target_Robot,null) - GetCenter();

                                _targetRotation = Mathf.Atan2(target_dir.x, target_dir.z) * Mathf.Rad2Deg;

                                float rotation = Mathf.MoveTowardsAngle(transform.eulerAngles.y, _targetRotation, rotatespeed);

                                Quaternion look = Quaternion.LookRotation(target_dir, Vector3.up);

                                float rotation_pitch = Mathf.Clamp(Mathf.DeltaAngle(0.0f, look.eulerAngles.x), -seedSlash_PitchLimit, seedSlash_PitchLimit);

                                // rotate to face input direction relative to camera position
                                transform.rotation = Quaternion.Euler(rotation_pitch, rotation, 0.0f);
                            }
                            else
                            {
                                Vector3 target_dir = GetFinalTargetingPosition(Target_Robot,null) - GetCenter();

                                _targetRotation = Mathf.Atan2(target_dir.x, target_dir.z) * Mathf.Rad2Deg;

                                float rotation = Mathf.MoveTowardsAngle(transform.eulerAngles.y, _targetRotation, rotatespeed);

                                // rotate to face input direction relative to camera position
                                transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);
                            }
                        }

                        bool slash = false;
                        bool lowerslash = false;

                        if (Target_Robot == null)
                        {
                            if(subState_Slash == SubState_Slash.DashSlash)
                            {
                                if(event_swing)
                                    slash = true;
                            }
                            else
                                slash = true;
                        }
                        else
                        {
                            if(lowerBodyState == LowerBodyState.VOIDSHIFT && Vector3.Distance(GetFinalTargetingPosition(Target_Robot,null),GetCenter()) < voidshift_limit_distance)
                            {
                                lowerBodyState = LowerBodyState.SLASH_DASH;
                            }

                            Vector3 rel = GetFinalTargetingPosition(Target_Robot,null) - GetCenter();

                            if (subState_Slash == SubState_Slash.AirSlashSeed || subState_Slash == SubState_Slash.SlideSlashSeed)
                            {
                                if (rel.magnitude < Sword.motionProperty[subState_Slash].SlashDistance * transform.lossyScale.x)
                                {
                                    slash = true;
                                }
                            }
                            else
                            {
                                float rely = rel.y;
                                rel.y = 0.0f;

                                if (rel.magnitude < Sword.motionProperty[subState_Slash].SlashDistance * transform.lossyScale.x && rely < 1.0f && rely > -3.0f)
                                {
                                    slash = true;
                                }
                            }

                          

                            //if(Target_Robot.GetTargetPosition().y < Chest.transform.position.y - 0.00852969*Chest.transform.lossyScale.y)
                            if (Target_Robot.lowerBodyState == LowerBodyState.DOWN || Target_Robot.lowerBodyState == LowerBodyState.GETUP)
                            {
                                lowerslash = true;
                            }

                            if (Target_Robot.transform.lossyScale.y <= transform.lossyScale.y * 0.501
                                && GetFinalTargetingPosition(Target_Robot,null).y < GetCenter().y)
                            {
                                lowerslash = true;
                            }

                            if(lowerBodyState == LowerBodyState.SLASH_DASH && (subState_Slash == SubState_Slash.AirSlashSeed || subState_Slash == SubState_Slash.SlideSlashSeed)
                                && lowerslash && Sword.haslowerslash)
                            {
                                if (Target_Robot != null)
                                {
                                    Vector3 target_dir = GetFinalTargetingPosition(Target_Robot,null) - GetCenter();

                                    _targetRotation = Mathf.Atan2(target_dir.x, target_dir.z) * Mathf.Rad2Deg;

                                    float rotation = _targetRotation;

                                    // rotate to face input direction relative to camera position
                                    transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);
                                }

                                lowerBodyState = LowerBodyState.JumpSlash;
                                upperBodyState = UpperBodyState.JumpSlash;
                                intend_animator_speed = 1.0f;
                                event_slash = false;
                                event_acceptnextslash = false;
                                combo_reserved = false;
                                jumpslash_end_forward = false;
                                jumpslash_as_lowerslash = true;
                                Sword.slashing = false;
                                slash_followthrough = -1;
                                Sword.emitting = true;
                                Sword.sweep = false;
                                StartSeeking();
                                slash_count = 0;
                                Sword.damage = Sword.slashMotionInfo[SubState_Slash.LowerSlash].damage[slash_count];
                                Sword.knockBackType = KnockBackType_Deal.Finish;
                                //stepremain = Sword.motionProperty[LowerBodyState.JumpSlash_Jump].DashLength;

                                //_animator.CrossFadeInFixedTime(_animIDAir, 0.5f, 0);
                                //_animator.CrossFadeInFixedTime(Sword.slashMotionInfo[LowerBodyState.JumpSlash]._animID[slash_count], 0.0f, 2);
                                _animator.CrossFadeInFixedTime(Sword.slashMotionInfo[SubState_Slash.JumpSlash]._animID[slash_count], 0.0f, 0);
                                //_animator.SetLayerWeight(2, 1.0f);
                                _animator.SetFloat("SlashSpeed", 0.0f);
                                audioSource.PlayOneShot(audioClip_Swing);

                                _verticalVelocity = InitialVerticalSpeed_JumpSlash*0.5f;
                                //_verticalVelocity = Sword.motionProperty[LowerBodyState.JumpSlash_Jump].DashSpeed;

                                //if (robotParameter.itemFlag.HasFlag(ItemFlag.InfightBoost))
                                //    _verticalVelocity *= 1.5f;

                                _controller.Move(new Vector3(0.0f, 0.1f, 0.0f));


                                slash = false;
                            }
                        }

                        if(lowerBodyState == LowerBodyState.SLASH_DASH)
                            stepremain--;

                        if ( (slash || stepremain <= 0) && (subState_Slash != SubState_Slash.DashSlash || event_swing))
                        {
                            if (subState_Slash == SubState_Slash.GroundSlash || subState_Slash == SubState_Slash.QuickSlash)
                            {
                                if (lowerslash)
                                    subState_Slash = SubState_Slash.LowerSlash;
                            }

                            lowerBodyState = LowerBodyState.SLASH;
                            upperBodyState = UpperBodyState.SLASH;
                            intend_animator_speed = 1.0f;
                            event_slash = false;
                            event_acceptnextslash = false;
                            combo_reserved = false;
                            if (subState_Slash != SubState_Slash.DashSlash)
                                Sword.slashing = false;
                            slash_followthrough = -1;
                            slash_count = 0;

                            Sword.damage = Sword.slashMotionInfo[subState_Slash].damage[slash_count];
 
                            if (subState_Slash == SubState_Slash.AirSlash)
                                Sword.knockBackType = KnockBackType_Deal.Normal;
                            else if(subState_Slash == SubState_Slash.DashSlash)
                                Sword.knockBackType = KnockBackType_Deal.KnockUp;
                            else if (subState_Slash == SubState_Slash.AirSlashSeed || subState_Slash == SubState_Slash.SlideSlashSeed)
                                Sword.knockBackType = KnockBackType_Deal.Aerial;
                            else
                                Sword.knockBackType = slash_count < Sword.slashMotionInfo[subState_Slash].num - 1 ? KnockBackType_Deal.Normal : KnockBackType_Deal.Finish;

                            _verticalVelocity = 0.0f; // 振りかぶってからOnDropAirまでの間に垂直速度が維持されてるとずれる

                            if (subState_Slash != SubState_Slash.DashSlash)
                                _animator.CrossFadeInFixedTime(Sword.slashMotionInfo[subState_Slash]._animID[slash_count], 0.0f, 0);

                            audioSource.PlayOneShot(audioClip_Swing);
                        }

                        if (robotParameter.itemFlag.HasFlag(ItemFlag.SeedOfArts))
                        {
                            GroundedCheck();

                            if (!Grounded)
                            {
                                if (robotParameter.itemFlag.HasFlag(ItemFlag.NextDrive))
                                    AcceptDash(true);
                            }
                            else
                            {
                                if (robotParameter.itemFlag.HasFlag(ItemFlag.ExtremeSlide) && !prev_sprint)
                                    AcceptStep(true);
                            }
                        }
                        else
                        {
                            if (dicSubStateSlashType[subState_Slash] == SubState_SlashType.AIR)
                            {
                                if (robotParameter.itemFlag.HasFlag(ItemFlag.NextDrive))
                                    AcceptDash(true);
                            }
                            else
                            {
                                if (robotParameter.itemFlag.HasFlag(ItemFlag.ExtremeSlide) && !prev_sprint)
                                    AcceptStep(true);
                            }
                        }

                        if (robotParameter.itemFlag.HasFlag(ItemFlag.AssaultArmor))
                            invulnerable = true;
                    }
                    break;
                case LowerBodyState.KNOCKBACK:
                    {
                        // a reference to the players current horizontal velocity
                        float currentHorizontalSpeed = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude;
                        float speedOffset = 0.1f;

                        targetSpeed = 0.0f;



                        if (speed_overrideby_knockback) // リセットはLowerBodyMoveの末尾。（こことかでやる作りだと漏れたときのバグが怖い）
                        {

                        }
                        // accelerate or decelerate to target speed
                        else if (
                            //currentHorizontalSpeed < targetSpeed - speedOffset ||
                            currentHorizontalSpeed > targetSpeed + speedOffset
                            )
                        {
                            // creates curved result rather than a linear one giving a more organic speed change
                            // note T in Lerp is clamped, so we don't need to clamp our speed
                            _speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed,
                                Time.deltaTime * robotParameter.SpeedChangeRate);

                            // round speed to 3 decimal places
                            _speed = Mathf.Round(_speed * 1000f) / 1000f;
                        }

                        if (event_knockbacked)
                        {
                            if(Grounded)
                                TransitLowerBodyState(LowerBodyState.STAND);
                            else
                                TransitLowerBodyState(LowerBodyState.AIR);

                        }


                        if(knockBackType_Taken != KnockBackType_Taken.Aerial)
                            JumpAndGravity();

                        GroundedCheck();
                        regen_boost_now = true;
                    }
                    break;
                case LowerBodyState.SLASH:
                    {
                        _animationBlend = 0.0f;

                        _speed = 0.0f;

                        if (slash_followthrough >= 0)
                        {
                            slash_followthrough--;

                            if(slash_followthrough <= 0)
                            {
                                Sword.emitting = false;

                                if (dicSubStateSlashType[subState_Slash] == SubState_SlashType.AIR)
                                    TransitLowerBodyState(LowerBodyState.AIR);
                                else
                                    TransitLowerBodyState(LowerBodyState.STAND);
                            }
                        }

                        if (Target_Robot != null)
                        {
                            if (Sword.dashslash_cutthrough && subState_Slash == SubState_Slash.DashSlash)
                            {

                                Vector3 targetOffset = dashslash_offset;

                                Vector3 targetPos = GetFinalTargetingPosition(Target_Robot,null) + targetOffset.normalized * (Sword.motionProperty[SubState_Slash.DashSlash].SlashDistance * transform.lossyScale.x * 0.9f);

                                Vector3 targetDirection = (targetPos - GetCenter()).normalized;

                                //_targetRotation = Mathf.Atan2(targetDirection.x, targetDirection.z) * Mathf.Rad2Deg;

                                //float rotation = Mathf.MoveTowardsAngle(transform.eulerAngles.y, _targetRotation, rotatespeed);

                                // rotate to face input direction relative to camera position
                                //transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);*/

                                //if ((Target_Robot.GetTargetPosition() - GetCenter()).magnitude > Sword.SlashDistance * transform.lossyScale.x)
                                {
                                    _speed = targetSpeed = Sword.motionProperty[SubState_Slash.DashSlash].DashSpeed;
                                }
                            }
                            else
                            {
                                if (!Sword.slashing || (subState_Slash == SubState_Slash.RollingSlash && slash_count < Sword.slashMotionInfo[subState_Slash].num - 1))
                                {
                                    if (subState_Slash == SubState_Slash.AirSlashSeed || subState_Slash == SubState_Slash.SlideSlashSeed
                                        || (robotParameter.itemFlag.HasFlag(ItemFlag.SeedOfArts) && subState_Slash == SubState_Slash.RollingSlash))
                                    {
                                        Vector3 target_dir = GetFinalTargetingPosition(Target_Robot,null) - GetCenter();

                                        _targetRotation = Mathf.Atan2(target_dir.x, target_dir.z) * Mathf.Rad2Deg;

                                        float rotation = Mathf.MoveTowardsAngle(transform.eulerAngles.y, _targetRotation, RotateSpeed_BeforeSlash);

                                        Quaternion look = Quaternion.LookRotation(target_dir, Vector3.up);

                                        float rotation_pitch = Mathf.Clamp(Mathf.DeltaAngle(0.0f, look.eulerAngles.x), -seedSlash_PitchLimit, seedSlash_PitchLimit);

                                        // rotate to face input direction relative to camera position
                                        transform.rotation = Quaternion.Euler(rotation_pitch, rotation, 0.0f);
                                    }
                                    else
                                    {
                                        Vector3 target_dir = GetFinalTargetingPosition(Target_Robot,null) - GetCenter();

                                        _targetRotation = Mathf.Atan2(target_dir.x, target_dir.z) * Mathf.Rad2Deg;

                                        float rotation = Mathf.MoveTowardsAngle(transform.eulerAngles.y, _targetRotation, RotateSpeed_BeforeSlash);

                                        // rotate to face input direction relative to camera position
                                        transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);
                                    }




                                    if ((GetFinalTargetingPosition(Target_Robot,null) - GetCenter()).magnitude > Sword.motionProperty[subState_Slash].SlashDistance * transform.lossyScale.x)
                                    {
                                        if (subState_Slash == SubState_Slash.AirSlashSeed || subState_Slash == SubState_Slash.SlideSlashSeed
                                            || (robotParameter.itemFlag.HasFlag(ItemFlag.SeedOfArts) && subState_Slash == SubState_Slash.RollingSlash))
                                        {
                                            Vector3 target_dir = GetFinalTargetingPosition(Target_Robot,null) - GetCenter();

                                            target_dir = target_dir.normalized;

                                            _verticalVelocity = robotParameter.InfightCorrectSpeed * target_dir.y;

                                            target_dir.y = 0.0f;

                                            _speed = targetSpeed = robotParameter.InfightCorrectSpeed*target_dir.magnitude;
                                        }
                                        else
                                        {
                                            _speed = targetSpeed = robotParameter.InfightCorrectSpeed;
                                        }
                                      
                                    }
                                }
                            }
                        }
                        else
                        {
                            if (subState_Slash ==SubState_Slash.DashSlash)
                            {
                                _speed = targetSpeed = Sword.motionProperty[SubState_Slash.DashSlash].DashSpeed;
                            }
                        }

                        //targetSpeed = 0.0f;
                        //_speed = targetSpeed = /*event_stepbegin ? */robotParameter.MoveSpeed/* : 0.0f*/;


                        if (subState_Slash == SubState_Slash.DashSlash && Sword.dashslash_cutthrough)
                            boosting = true;

                        bool air_to_ground_chain = subState_Slash == SubState_Slash.AirSlash && Grounded;

                        //if (Sword.hitHistoryRCCount == 0)
                        {
                            if ( ((slash_dispatch && ringMenuDir == RingMenuDir.Center) || Sword.motionProperty[subState_Slash].ForceProceed)
                                && (slash_count < Sword.slashMotionInfo[subState_Slash].num - 1 || air_to_ground_chain))
                            {
                                combo_reserved = true;

                                if (robotParameter.itemFlag.HasFlag(ItemFlag.SpinningSlash) &&  _input.move.y < 0.0f && subState_Slash != SubState_Slash.RollingSlash)
                                {
                                    comboType = ComboType.ROLLINGSLASH;
                                }
                                else if (robotParameter.itemFlag.HasFlag(ItemFlag.DashSlash) && _input.move.y > 0.0f && subState_Slash != SubState_Slash.RollingSlash)
                                {
                                    comboType = ComboType.DASHSLASH;
                                }
                                else
                                    comboType = ComboType.SLASH;
                            }

                            if (fire_dispatch && ringMenuDir == RingMenuDir.Center && robotParameter.itemFlag.HasFlag(ItemFlag.QuickDraw))
                            {
                                combo_reserved = true;
                                comboType = ComboType.SHOOT;
                            }
                        }

                    

                        bool combo_accepted = false;

                        if(combo_reserved)
                        {
                            combo_accepted = comboType != ComboType.SHOOT || Sword.hitHistoryRCCount > 0;
                        }

                        if (combo_accepted && (event_acceptnextslash || comboType == ComboType.SHOOT))
                            event_slash = true;

                        if (event_slash)
                        {
                            slash_count++;
                            if (!combo_accepted)
                            {

                                if(slash_followthrough <= 0)
                                    slash_followthrough = 15;
                            }
                            else
                            {
                                if (comboType == ComboType.SLASH || comboType == ComboType.ROLLINGSLASH || comboType == ComboType.DASHSLASH)
                                {
                                    if (air_to_ground_chain)
                                    {
                                        bool lowerslash = false;

                                        if (Target_Robot == null)
                                        {

                                        }
                                        else
                                        {
                                            if (Target_Robot.lowerBodyState == LowerBodyState.DOWN || Target_Robot.lowerBodyState == LowerBodyState.GETUP)
                                            {
                                                lowerslash = true;
                                            }

                                            if (Target_Robot.transform.lossyScale.y <= transform.lossyScale.y * 0.501
                                                && GetFinalTargetingPosition(Target_Robot,null).y < GetCenter().y)
                                            {
                                                lowerslash = true;
                                            }
                                        }

                                        if (lowerslash)
                                        {
                                            subState_Slash = SubState_Slash.LowerSlash;
                                        }
                                        else
                                        {
                                            subState_Slash = SubState_Slash.QuickSlash;
                                        }
                                        slash_count = 0;
                                    }

                                    if (comboType == ComboType.ROLLINGSLASH && Sword.hitHistoryRCCount > 0)
                                    {
                                        subState_Slash = SubState_Slash.RollingSlash;
                                        slash_count = 0;
                                    }

                                    if (comboType == ComboType.DASHSLASH && Sword.hitHistoryRCCount > 0)
                                    {
                                        DoDashSlash(true);
                                    }
                                    else
                                    {
                                        event_slash = false;
                                        event_acceptnextslash = false;
                                        combo_reserved = false;
                                        Sword.slashing = false;
                                        slash_followthrough = -1;
                                        _verticalVelocity = 0.0f;
          
                                        Sword.damage = Sword.slashMotionInfo[subState_Slash].damage[slash_count];

                                        if (subState_Slash == SubState_Slash.AirSlashSeed || subState_Slash == SubState_Slash.SlideSlashSeed)
                                            Sword.knockBackType = slash_count < Sword.slashMotionInfo[subState_Slash].num - 1 ? KnockBackType_Deal.Aerial : KnockBackType_Deal.Finish;
                                        else if (subState_Slash == SubState_Slash.DashSlash)
                                            Sword.knockBackType = KnockBackType_Deal.KnockUp;
                                        else if (subState_Slash == SubState_Slash.RollingSlash && robotParameter.itemFlag.HasFlag(ItemFlag.SeedOfArts))
                                            Sword.knockBackType = slash_count < Sword.slashMotionInfo[subState_Slash].num - 1 ? KnockBackType_Deal.Aerial : KnockBackType_Deal.Finish;
                                        else
                                            Sword.knockBackType = slash_count < Sword.slashMotionInfo[subState_Slash].num - 1 ? KnockBackType_Deal.Normal : KnockBackType_Deal.Finish;

                                        _animator.CrossFadeInFixedTime(Sword.slashMotionInfo[subState_Slash]._animID[slash_count], 0.0f, 0);
                                        audioSource.PlayOneShot(audioClip_Swing);
                                    }
                                }
                                else
                                {

                                    if (dicSubStateSlashType[subState_Slash] == SubState_SlashType.AIR)
                                        TransitLowerBodyState(LowerBodyState.AIR);
                                    else
                                        TransitLowerBodyState(LowerBodyState.STAND);

                                    DoMainFire(0.0f, true);

                                    Sword.emitting = false;
                                }
                            }
                        }

                        if (!robotParameter.itemFlag.HasFlag(ItemFlag.SeedOfArts))
                            JumpAndGravity();

                        GroundedCheck();

                        if (robotParameter.itemFlag.HasFlag(ItemFlag.SeedOfArts))
                        {
                            if (!Grounded)
                            {
                                if (robotParameter.itemFlag.HasFlag(ItemFlag.NextDrive))
                                    AcceptDash(true);
                            }
                            else
                            {
                                if (robotParameter.itemFlag.HasFlag(ItemFlag.ExtremeSlide) && !prev_sprint)
                                    AcceptStep(true);
                            }
                        }
                        else
                        {
                            if (dicSubStateSlashType[subState_Slash] == SubState_SlashType.AIR)
                            {
                                if (robotParameter.itemFlag.HasFlag(ItemFlag.NextDrive))
                                    AcceptDash(true);
                            }
                            else
                            {
                                if (robotParameter.itemFlag.HasFlag(ItemFlag.ExtremeSlide) && !prev_sprint)
                                    AcceptStep(true);
                            }
                        }

                        break;


                    }
                case LowerBodyState.JumpSlash:
                    {
                        //_speed = targetSpeed = 0.0f;

                        float dist_xz = float.MinValue;
                        //float dist_y = float.MaxValue;

                        if (Target_Robot != null)
                        {
                            Vector3 target_dir = GetFinalTargetingPosition(Target_Robot,null) - GetCenter();

                            _targetRotation = Mathf.Atan2(target_dir.x, target_dir.z) * Mathf.Rad2Deg;

                            float rotatespeed = Sword.motionProperty[SubState_Slash.JumpSlash_Jump].RotateSpeed;


                            float rotation = Mathf.MoveTowardsAngle(transform.eulerAngles.y, _targetRotation, rotatespeed);

                            // rotate to face input direction relative to camera position
                            transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);

                            Vector3 sub_xz = (GetFinalTargetingPosition(Target_Robot, null) - GetCenter());
                            //dist_y = sub_xz.y;

                            sub_xz.y = 0.0f;

                            dist_xz = sub_xz.magnitude;
                        }




                        if (dist_xz > Sword.motionProperty[SubState_Slash.JumpSlash_Jump].SlashDistance * transform.lossyScale.x)
                        {

                        }
                        else
                        {
                            jumpslash_end_forward = true;
                            _speed = targetSpeed = 0.0f;
                        }

                        if (!jumpslash_end_forward)
                        {
                            if(jumpslash_as_lowerslash)
                                _speed = targetSpeed = Sword.motionProperty[SubState_Slash.AirSlashSeed].DashSpeed;
                            else
                                _speed = targetSpeed = Sword.motionProperty[SubState_Slash.JumpSlash_Jump].DashSpeed;
                        }
                        else
                            _speed = targetSpeed = Mathf.Max(_speed - robotParameter.SpeedChangeRate, 0.0f);


                        /*   if (dist_xz > -dist_y + Sword.motionProperty[LowerBodyState.JumpSlash_Jump].SlashDistance * transform.lossyScale.x)
                           {

                           }
                           else
                           {
                               //if (stepremain < 10)
                               //    stepremain = 0;


                           }*/

                        //if (robotParameter.itemFlag.HasFlag(ItemFlag.InfightBoost))
                        //{
                        //    _verticalVelocity = Mathf.Max(_verticalVelocity + robotParameter.Gravity * 1.5f * Time.deltaTime * 4, -Sword.motionProperty[LowerBodyState.JumpSlash_Jump].DashSpeed * 1.5f);
                        //}
                        //else
                        //{
                            _verticalVelocity = Mathf.Max(_verticalVelocity + robotParameter.Gravity * Time.deltaTime * 6, -InitialVerticalSpeed_JumpSlash/*float.MinValue*/);
                        //}

                        if (_verticalVelocity < 0.0f)
                        {
                            _animator.SetFloat("SlashSpeed", 0.5f);
                            //jumpslash_end_forward = true;
                            boosting = false;
                        }
                        else
                            boosting = true;



                        /* if (stepremain > 0)
                         {
                             stepremain--;
                             //_verticalVelocity = Sword.motionProperty[LowerBodyState.JumpSlash_Jump].DashSpeed;

                             //_verticalVelocity = robotParameter.AscendingVelocity * 2;
                         }
                         else*/
                        {



                            // _verticalVelocity = Mathf.Max(_verticalVelocity- robotParameter.SpeedChangeRate, -Sword.motionProperty[LowerBodyState.JumpSlash_Jump].DashSpeed);



                            if (event_slash/* && _verticalVelocity == -Sword.motionProperty[LowerBodyState.JumpSlash_Jump].DashSpeed*/)
                            {

                                if (Grounded)
                                {
                                    Sword.slashing = false;
                                    TransitLowerBodyState(LowerBodyState.JumpSlash_Ground);
                                    upperBodyState = UpperBodyState.JumpSlash_Ground;
                                }
                            }
                            else
                            {
                                if (robotParameter.itemFlag.HasFlag(ItemFlag.AssaultArmor))
                                    invulnerable = true;
                            }
                            GroundedCheck();
                        }


                        //_animator.SetFloat(_animIDVerticalSpeed, _verticalVelocity);

                    }
                    break;
                case LowerBodyState.SWEEP:

                    _speed = targetSpeed = _verticalVelocity = 0.0f;

                    if (event_slash || (Sword.hitHistoryRCCount <= 0 && event_acceptnextslash))
                    {
                        if(Grounded)
                            TransitLowerBodyState(LowerBodyState.STAND);
                        else
                            TransitLowerBodyState(LowerBodyState.AIR);
                    }
                    /*
                    if (Target_Robot != null)
                    {
                        Vector3 target_dir = Target_Robot.GetTargetedPosition() - GetCenter();

                        float rotation = transform.rotation.eulerAngles.y;

                        Quaternion look = Quaternion.LookRotation(target_dir, Vector3.up);

                        float rotation_pitch = Mathf.Clamp(Mathf.DeltaAngle(0.0f, look.eulerAngles.x), -seedSlash_PitchLimit, seedSlash_PitchLimit);

                        // rotate to face input direction relative to camera position
                        transform.rotation = Quaternion.Euler(rotation_pitch, rotation, 0.0f);
                    }
                    */

                    if (Sword.hitHistoryRCCount > 0)
                        AcceptSlash();
                    
                    if (Grounded)
                    {
                        if (robotParameter.itemFlag.HasFlag(ItemFlag.ExtremeSlide) && !prev_sprint)
                            AcceptStep(true);
                    }
                    else
                    {
                        if (robotParameter.itemFlag.HasFlag(ItemFlag.NextDrive))
                            AcceptDash(true);
                    }
                    break;
            }
        }

        if (lowerBodyState == LowerBodyState.VOIDSHIFT)
        {
            skinnedMeshRenderer.materials = material_in_voidshift;
            enqueueAfterimage_VoidShift.enabled = true;
        }
        else
        {
            skinnedMeshRenderer.materials = material_org;
            enqueueAfterimage_VoidShift.enabled = false;
            afterimageRenderer_VoidShift.Clear();
        }

        bool hitslow_now = false;
        if (hitslow_timer > 0)
        {
            hitslow_timer--;


            hitslow_now = true;
        }

        bool hitstop_now = false;
        if (hitstop_timer > 0)
        {
            hitstop_timer--;

            hitstop_now = true;
        }

        if (knockback_accum_reset_timer > 0)
        {
            knockback_accum_reset_timer--;
        }
        else
            knockback_accum = 0;

        if (!hitslow_now && !hitstop_now)
        {

            if (lowerBodyState == LowerBodyState.STEP || lowerBodyState == LowerBodyState.ROLLINGFIRE || lowerBodyState == LowerBodyState.AIRROLLINGFIRE
            || lowerBodyState == LowerBodyState.ROLLINGHEAVYFIRE || lowerBodyState == LowerBodyState.AIRROLLINGHEAVYFIRE)
            {
                Vector3 targetDirection;

                float stepangle = 0.0f;

                float steptargetdegree;

                switch (stepDirection)
                {
                    case StepDirection.LEFT:
                        steptargetdegree = _cinemachineTargetYaw - 90.0f;
                        break;
                    case StepDirection.RIGHT:
                        steptargetdegree = _cinemachineTargetYaw + 90.0f;
                        break;
                    case StepDirection.BACKWARD:
                        steptargetdegree = _cinemachineTargetYaw + 180.0f;
                        break;
                    case StepDirection.FORWARD:
                        steptargetdegree = _cinemachineTargetYaw;
                        break;
                    case StepDirection.FORWARD_LEFT:
                        steptargetdegree = _cinemachineTargetYaw - 45.0f;
                        break;
                    case StepDirection.FORWARD_RIGHT:
                        steptargetdegree = _cinemachineTargetYaw + 45.0f;
                        break;
                    case StepDirection.BACKWARD_LEFT:
                        steptargetdegree = _cinemachineTargetYaw - 135.0f;
                        break;
                    //case StepDirection.BACKWARD_RIGHT:
                    default:
                        steptargetdegree = _cinemachineTargetYaw + 135.0f;
                        break;
                }

                switch (stepMotion)
                {
                    case StepMotion.LEFT:
                        stepangle = -90.0f;
                        steptargetrotation = steptargetdegree + 90.0f;
                        break;
                    case StepMotion.RIGHT:
                        stepangle = 90.0f;
                        steptargetrotation = steptargetdegree - 90.0f;
                        break;
                    case StepMotion.BACKWARD:
                        stepangle = -180.0f;
                        steptargetrotation = steptargetdegree + 180.0f;
                        break;
                    case StepMotion.FORWARD:
                        stepangle = 0.0f;
                        steptargetrotation = steptargetdegree;
                        break;
                }

                targetDirection = Quaternion.Euler(0.0f, transform.eulerAngles.y + stepangle, 0.0f) * Vector3.forward;

                if(lowerBodyState == LowerBodyState.STEP)
                    transform.rotation = Quaternion.Euler(0.0f, Mathf.MoveTowardsAngle(transform.eulerAngles.y, steptargetrotation, ground_boost_now ? robotParameter.DashRotateSpeed : robotParameter.RotateSpeed), 0.0f);

                // move the player
                MoveAccordingTerrain(targetDirection.normalized * (_speed * Time.deltaTime) +
                                 new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);
            }
            else if (lowerBodyState == LowerBodyState.KNOCKBACK || lowerBodyState == LowerBodyState.DOWN)
            {


                Vector3 targetDirection;


                targetDirection = knockbackdir;


                //transform.rotation = Quaternion.Euler(0.0f, Mathf.MoveTowardsAngle(transform.eulerAngles.y, steptargetrotation, 1.0f), 0.0f);

                // move the player
                MoveAccordingTerrain(targetDirection.normalized * (_speed * Time.deltaTime) +
                                 new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);
            }
            else if ( (lowerBodyState == LowerBodyState.SLASH_DASH || lowerBodyState == LowerBodyState.VOIDSHIFT) && (subState_Slash != SubState_Slash.DashSlash && dicSubStateSlashType[subState_Slash] == SubState_SlashType.AIR))
            {
                Vector3 targetDirection;


                if (Target_Robot != null)
                {
 
                    Vector3 targetOffset = (GetCenter() - GetFinalTargetingPosition(Target_Robot,null));

                    

                    if (subState_Slash == SubState_Slash.AirSlashSeed || subState_Slash == SubState_Slash.SlideSlashSeed)
                    {
                        //Vector3 targetOffset_Horiz = targetOffset;
                        //targetOffset_Horiz.y = 0.0f;

                        //float rotation_pitch = Mathf.Asin(Vector3.Cross(targetOffset, targetOffset_Horiz).magnitude / targetOffset.magnitude / targetOffset_Horiz.magnitude) * Mathf.Rad2Deg;

                        Quaternion look = Quaternion.LookRotation(targetOffset, Vector3.up);

                        float rotation_pitch = Mathf.Clamp(Mathf.DeltaAngle(0.0f,look.eulerAngles.x), -seedSlash_PitchLimit, seedSlash_PitchLimit);

                        targetOffset = Quaternion.Euler(rotation_pitch, look.eulerAngles.y, look.eulerAngles.z) *Vector3.forward;
                    }
                    else
                        targetOffset.y = 0.0f;

                    Vector3 targetPos = GetFinalTargetingPosition(Target_Robot,null) + targetOffset.normalized * (Sword.motionProperty[subState_Slash].SlashDistance * transform.lossyScale.x * 0.9f);

                    targetDirection = (targetPos - GetCenter()).normalized;

                    if (subState_Slash == SubState_Slash.DashSlash)
                        targetDirection.y = Mathf.Min(Mathf.Max(targetDirection.y, Mathf.Sin(-15.0f * Mathf.Deg2Rad)), Mathf.Sin(15.0f * Mathf.Deg2Rad));

                    if(subState_Slash == SubState_Slash.SlideSlashSeed && lowerBodyState != LowerBodyState.VOIDSHIFT)
                    {
                        Quaternion targetQ = Quaternion.LookRotation(targetDirection);
                        if (stepDirection == StepDirection.LEFT)
                        {
                            targetDirection = targetQ*Quaternion.Euler(0.0f, -30.0f, 0.0f)*Vector3.forward;
                        }
                        else
                            targetDirection = targetQ * Quaternion.Euler(0.0f, 30.0f, 0.0f) * Vector3.forward;
                    }

                    _verticalVelocity = targetDirection.y * _speed;

                    targetDirection.y = 0.0f;

                }
                else
                {
                    targetDirection = (transform.rotation * Vector3.forward).normalized;
                }




                // move the player
                MoveAccordingTerrain(targetDirection * (_speed * Time.deltaTime) +
                                 new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);
            }
            else if ( (lowerBodyState == LowerBodyState.SLASH_DASH || lowerBodyState == LowerBodyState.VOIDSHIFT) && subState_Slash == SubState_Slash.DashSlash) // Sword.dashslash_cutthrough有効時のDASHSLASH_DASH
            {
                Vector3 targetDirection;


                if (Target_Robot != null)
                {
                    Vector3 targetOffset = dashslash_offset;

                    Vector3 targetPos = GetFinalTargetingPosition(Target_Robot,null) + targetOffset.normalized * (Sword.motionProperty[subState_Slash].SlashDistance * transform.lossyScale.x * 0.9f);

                    targetDirection = (targetPos - GetCenter()).normalized;

                    targetDirection.y = Math.Min(Math.Max(targetDirection.y, -0.25f), 0.25f);

                    targetDirection = targetDirection.normalized;

                    _verticalVelocity = targetDirection.y * _speed;

                    targetDirection.y = 0.0f;

                    targetDirection = transform.rotation * Vector3.forward * targetDirection.magnitude;
                }
                else
                {
                    targetDirection = (transform.rotation * Vector3.forward).normalized;
                }




                // move the player
                MoveAccordingTerrain(targetDirection * (_speed * Time.deltaTime) +
                                 new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);
            }
            else if (
                (robotParameter.itemFlag.HasFlag(ItemFlag.Hovercraft) &&
                (lowerBodyState == LowerBodyState.STEPGROUND || lowerBodyState == LowerBodyState.SUBFIRE || lowerBodyState == LowerBodyState.FIRE
                || lowerBodyState == LowerBodyState.HEAVYFIRE || lowerBodyState == LowerBodyState.STEADYHEAVYFIRE))
                ||
                (ground_boost_now && (lowerBodyState == LowerBodyState.SUBFIRE || lowerBodyState == LowerBodyState.FIRE || lowerBodyState == LowerBodyState.HEAVYFIRE))
                )
            {

                float speedOffset = 0.1f;

                targetSpeed = 0.0f;

                float brakefactor = 0.10f;

                if (ground_boost_now)
                    brakefactor = 0.05f;

                // a reference to the players current horizontal velocity
                float currentHorizontalSpeed_X = _controller.velocity.x;


                // accelerate or decelerate to target speed
                if (currentHorizontalSpeed_X < targetSpeed - speedOffset ||
                    currentHorizontalSpeed_X > targetSpeed + speedOffset)
                {
                    // creates curved result rather than a linear one giving a more organic speed change
                    // note T in Lerp is clamped, so we don't need to clamp our speed
                    currentHorizontalSpeed_X = Mathf.Lerp(currentHorizontalSpeed_X, 0.0f, Time.deltaTime * robotParameter.SpeedChangeRate * brakefactor);

                    // round speed to 3 decimal places
                    currentHorizontalSpeed_X = Mathf.Round(currentHorizontalSpeed_X * 1000f) / 1000f;
                }
                else
                {
                    currentHorizontalSpeed_X = targetSpeed;
                }

                // a reference to the players current horizontal velocity
                float currentHorizontalSpeed_Z = _controller.velocity.z;


                // accelerate or decelerate to target speed
                if (currentHorizontalSpeed_Z < targetSpeed - speedOffset ||
                    currentHorizontalSpeed_Z > targetSpeed + speedOffset)
                {
                    // creates curved result rather than a linear one giving a more organic speed change
                    // note T in Lerp is clamped, so we don't need to clamp our speed
                    currentHorizontalSpeed_Z = Mathf.Lerp(currentHorizontalSpeed_Z, 0.0f, Time.deltaTime * robotParameter.SpeedChangeRate * brakefactor);

                    // round speed to 3 decimal places
                    currentHorizontalSpeed_Z = Mathf.Round(currentHorizontalSpeed_Z * 1000f) / 1000f;
                }
                else
                {
                    currentHorizontalSpeed_Z = targetSpeed;
                }

                if ((lowerBodyState == LowerBodyState.HEAVYFIRE || lowerBodyState == LowerBodyState.ROLLINGHEAVYFIRE || lowerBodyState == LowerBodyState.STEADYHEAVYFIRE) && !ground_boost_now)
                {
                    if (!backblast_processed)
                    {
                        Vector3 backBlastDir = -(rightWeapon.gameObject.transform.rotation * (Vector3.forward));

                        Vector3 backBlackDir_Horizontal = new Vector3(backBlastDir.x, 0.0f, backBlastDir.z);

                        currentHorizontalSpeed_X += 20.0f * backBlackDir_Horizontal.x;
                        currentHorizontalSpeed_Z += 20.0f * backBlackDir_Horizontal.z;

                        backblast_processed = true;
                    }
                }

                // move the player
                MoveAccordingTerrain(new Vector3(currentHorizontalSpeed_X, 0.0f, currentHorizontalSpeed_Z) * Time.deltaTime +
                                 new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);
            }
            else if (lowerBodyState == LowerBodyState.AIRHEAVYFIRE || lowerBodyState == LowerBodyState.HEAVYFIRE || lowerBodyState == LowerBodyState.AIRSTEADYHEAVYFIRE || lowerBodyState == LowerBodyState.STEADYHEAVYFIRE)
            {
                Vector3 targetDirection = transform.rotation * Vector3.back;

                // move the player
                MoveAccordingTerrain(targetDirection.normalized * (_speed * Time.deltaTime) +
                                 new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);
            }
            else if(lowerBodyState == LowerBodyState.AIR && robotParameter.itemFlag.HasFlag(ItemFlag.WaveRide))
            {
                Vector3 targetDirection = transform.rotation * Vector3.forward;
                float speedOffset = 0.1f;


                Vector3 currentHorizontalVelocity = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z);
                Vector3 targetHorizontalVelocity = targetDirection*targetSpeed;

                float dot = Vector3.Dot((targetHorizontalVelocity - currentHorizontalVelocity).normalized, targetHorizontalVelocity.normalized);
                float brakefactor;

                brakefactor = Mathf.Lerp(1.0f, 0.035f, Mathf.Clamp01(-(dot/Mathf.Cos(60.0f*Mathf.Deg2Rad))));

                // a reference to the players current horizontal velocity
                float currentHorizontalSpeed_X = _controller.velocity.x;
                float targetHorizontalSpeed_X = targetDirection.x * targetSpeed;

                // accelerate or decelerate to target speed
                if (currentHorizontalSpeed_X < targetSpeed - speedOffset ||
                    currentHorizontalSpeed_X > targetSpeed + speedOffset)
                {
                    // creates curved result rather than a linear one giving a more organic speed change
                    // note T in Lerp is clamped, so we don't need to clamp our speed
                    currentHorizontalSpeed_X = Mathf.Lerp(currentHorizontalSpeed_X, targetHorizontalSpeed_X, Time.deltaTime * robotParameter.SpeedChangeRate * brakefactor);

                    // round speed to 3 decimal places
                    currentHorizontalSpeed_X = Mathf.Round(currentHorizontalSpeed_X * 1000f) / 1000f;
                }
                else
                {
                    currentHorizontalSpeed_X = targetSpeed;
                }

                // a reference to the players current horizontal velocity
                float currentHorizontalSpeed_Z = _controller.velocity.z;
                float targetHorizontalSpeed_Z = targetDirection.z * targetSpeed;

                // accelerate or decelerate to target speed
                if (currentHorizontalSpeed_Z < targetSpeed - speedOffset ||
                    currentHorizontalSpeed_Z > targetSpeed + speedOffset)
                {
                    // creates curved result rather than a linear one giving a more organic speed change
                    // note T in Lerp is clamped, so we don't need to clamp our speed
                    currentHorizontalSpeed_Z = Mathf.Lerp(currentHorizontalSpeed_Z, targetHorizontalSpeed_Z, Time.deltaTime * robotParameter.SpeedChangeRate * brakefactor);

                    // round speed to 3 decimal places
                    currentHorizontalSpeed_Z = Mathf.Round(currentHorizontalSpeed_Z * 1000f) / 1000f;
                }
                else
                {
                    currentHorizontalSpeed_Z = targetSpeed;
                }

              
                MoveAccordingTerrain(new Vector3(currentHorizontalSpeed_X, 0.0f, currentHorizontalSpeed_Z) * Time.deltaTime +
                                 new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);
            }
            else
            {
                Vector3 targetDirection = transform.rotation * Vector3.forward;

                // move the player
                MoveAccordingTerrain(targetDirection.normalized * (_speed * Time.deltaTime) +
                                    new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);
            }

            if(regen_boost_now)
            {
                if (boost_regen_time <= 0)
                {
                    RegenBoost();
                }
                else
                    boost_regen_time--;
            }
            else
            {
                boost_regen_time = robotParameter.BoostRegenDelay;
            }
        }

        /*if(burst)
        {
            if (!_input.sprint)
                burst = false;
        }
        else
        {
            if(_input.sprint && _input.move == Vector2.zero)
                burst = true;
        }*/

        foreach (var thruster in thrusters)
        {
            thruster.emitting = boosting;
        }

        if (boosting)
        {
            if (!prev_boosting)
            {
                audioSource_Boost.Play();
            }
        }
        else
        {
            if (prev_boosting)
            {
                audioSource_Boost.Stop();
            }
        }

        prev_boosting = boosting;

        if (mirage_time > 0)
        {
            mirage_time--;

            if(mirage_time <= 0)
            {
                prev_virtual_targeted_position = virtual_targeted_position = GetCenter();
            }
        }
        else
        {
            prev_virtual_targeted_position = virtual_targeted_position;
            virtual_targeted_position = GetCenter();
            StopMirage();
        }

        if (!hitslow_now && !hitstop_now)
            speed_overrideby_knockback = false;

        shieldeffect.SetActive(invulnerable);
    }


    // ここで扱わないもの
    // KNOCKBACKへの移行は複雑すぎるのでTakeDamageにべた書き
    private void TransitLowerBodyState(LowerBodyState newState)
    {
        if (lowerBodyState == LowerBodyState.DOWN && newState != LowerBodyState.DOWN)
            _controller.height = org_controller_height;

        if (
            (lowerBodyState == LowerBodyState.SLASH && newState != LowerBodyState.SLASH)
            || (lowerBodyState == LowerBodyState.SWEEP && newState != LowerBodyState.SWEEP)
            )
        {
            Sword.emitting = false;
        }

        if (lowerBodyState == LowerBodyState.KNOCKBACK)
        {
            intend_animator_speed = 1.0f;
        }

        if (newState != LowerBodyState.DASH)
        {
            nextdrive = false;
        }
            
        if(
            (
            (lowerBodyState == LowerBodyState.SLASH || lowerBodyState == LowerBodyState.SLASH_DASH)
            && (newState != LowerBodyState.SLASH && newState != LowerBodyState.SLASH_DASH)
            && (subState_Slash == SubState_Slash.AirSlashSeed || subState_Slash == SubState_Slash.SlideSlashSeed)
            )
            ||
            lowerBodyState == LowerBodyState.SWEEP
            )
        {
            transform.rotation = Quaternion.Euler(0.0f, transform.eulerAngles.y, 0.0f);
        }

        switch (newState)
        {
            case LowerBodyState.AIR:

                if (lowerBodyState == LowerBodyState.DASH)
                    _animator.CrossFadeInFixedTime(_animIDAir, 0.25f, 0);
                else
                    _animator.CrossFadeInFixedTime(_animIDAir, 0.5f, 0);

                if (lowerBodyState == LowerBodyState.SLASH || lowerBodyState == LowerBodyState.SLASH_DASH || lowerBodyState == LowerBodyState.KNOCKBACK
                    || lowerBodyState == LowerBodyState.SWEEP)
                {
                    upperBodyState = UpperBodyState.STAND;
                }
             

                Grounded = false;
                break;
            case LowerBodyState.DOWN:
                if (lowerBodyState != LowerBodyState.DOWN)
                {
                    upperBodyState = UpperBodyState.DOWN;
                    _animator.Play(_animIDDown, 0, 0);
                    event_downed = false;
                    _controller.height = min_controller_height;
                }
                //_input.down = false;
                break;
            case LowerBodyState.GROUND:
            case LowerBodyState.GROUND_FIRE:
            case LowerBodyState.GROUND_SUBFIRE:
            case LowerBodyState.GROUND_HEAVYFIRE:
            case LowerBodyState.STEPGROUND:


                if (lowerBodyState == LowerBodyState.STEP)
                {
                    event_grounded = false;
                    animator.SetFloat("GroundSpeed", robotParameter.StepGroundSpeed);
                    _animator.CrossFadeInFixedTime(_animIDGround, 0.25f, 0, 0.15f);
                    audioSource.PlayOneShot(audioClip_Ground);
                }
                else
                {
                    if (newState == LowerBodyState.GROUND &&
                         (lowerBodyState == LowerBodyState.GROUND_FIRE || lowerBodyState == LowerBodyState.GROUND_SUBFIRE || lowerBodyState == LowerBodyState.GROUND_HEAVYFIRE)
                        )
                    {

                    }
                    else
                    {
                        animator.SetFloat("GroundSpeed", robotParameter.GroundSpeed);
                        _animator.Play(_animIDGround, 0, 0);
                        event_grounded = false;
                        audioSource.PlayOneShot(audioClip_Ground);
                    }
                }

                break;
            case LowerBodyState.JumpSlash_Ground:
                _animator.Play(Sword.slashMotionInfo[SubState_Slash.JumpSlash_Ground]._animID[0], 0, 0);
                event_grounded = false;
                break;
            case LowerBodyState.STAND:
                switch (lowerBodyState)
                {
                    case LowerBodyState.FIRE:
                        break;
                    case LowerBodyState.WALK:
                        _animator.CrossFadeInFixedTime(_animIDStand, 0.5f, 0);
                        break;
                    case LowerBodyState.GROUND:
                    case LowerBodyState.GROUND_FIRE:
                    case LowerBodyState.GROUND_SUBFIRE:
                    case LowerBodyState.GROUND_HEAVYFIRE:
                    case LowerBodyState.STEPGROUND:
                        _animator.CrossFadeInFixedTime(_animIDStand, 0.5f, 0);
                        break;
                    case LowerBodyState.GETUP:
                        upperBodyState = UpperBodyState.STAND;
                        _animator.Play(_animIDStand, 0, 0);
                        _controller.height = org_controller_height;
                        _verticalVelocity = 0.0f;
                        break;
                    case LowerBodyState.KNOCKBACK:
                    case LowerBodyState.SLASH:
                    case LowerBodyState.JumpSlash_Ground:
                    case LowerBodyState.SWEEP:
                        upperBodyState = UpperBodyState.STAND;
                        _animator.CrossFadeInFixedTime(_animIDStand, 0.5f, 0);

                        if (lowerBodyState == LowerBodyState.JumpSlash_Ground)
                        {
                            _animator.CrossFadeInFixedTime(ChooseDualwieldStandMotion(), 0.5f, 2);
                        }

                        break;
                }
                break;
        }

        lowerBodyState = newState;
    }

    //AIから使う
    static public StepDirection determineStepDirection(Vector3 inputDirection)
    {
        float stepdirectiondegree = Mathf.Atan2(inputDirection.x, inputDirection.z) * Mathf.Rad2Deg;

        /* if (stepdirectiondegree >= 135.0f || stepdirectiondegree <= -135.0f)
             return StepDirection.BACKWARD;
         else if (stepdirectiondegree <= 45.0f && stepdirectiondegree >= -45.0f)
             return StepDirection.FORWARD;
         else if (stepdirectiondegree > 45.0f && stepdirectiondegree < 135.0f)
             return StepDirection.RIGHT;
         else// if (stepdirectiondegree > -135.0f && stepdirectiondegree < -45.0f)
             return StepDirection.LEFT;*/

        if (stepdirectiondegree >= 157.5f || stepdirectiondegree <= -157.5f)
            return StepDirection.BACKWARD;
        else if (stepdirectiondegree > -157.5f && stepdirectiondegree < -112.5f)
            return StepDirection.BACKWARD_LEFT;
        else if (stepdirectiondegree >= -112.5f && stepdirectiondegree <= -67.5f)
            return StepDirection.LEFT;
        else if (stepdirectiondegree > -67.5f && stepdirectiondegree < -22.5f)
            return StepDirection.FORWARD_LEFT;
        else if (stepdirectiondegree >= -22.5f && stepdirectiondegree <= 22.5f)
            return StepDirection.FORWARD;
        else if (stepdirectiondegree < 67.5f && stepdirectiondegree > 22.5f)
            return StepDirection.FORWARD_RIGHT;
        else if (stepdirectiondegree <= 112.5f && stepdirectiondegree >= 67.5f)
            return StepDirection.RIGHT;
        else //if (stepdirectiondegree < 157.5f && stepdirectiondegree > 112.5f)
            return StepDirection.BACKWARD_RIGHT;
    }

    float degreeFromStepDirection(StepDirection stepDirection)
    {
        switch (stepDirection)
        {
            case StepDirection.LEFT:
                return -90.0f;
            case StepDirection.BACKWARD:
                return 180.0f;
            case StepDirection.RIGHT:
                return 90.0f;
            case StepDirection.FORWARD:
                return 0.0f;
            case StepDirection.FORWARD_LEFT:
                return -45.0f;
            case StepDirection.BACKWARD_LEFT:
                return -135.0f;
            case StepDirection.FORWARD_RIGHT:
                return 45.0f;
            //case StepDirection.BACKWARD_RIGHT:
            default:
                return 135.0f;
        }
    }

    private void StartStep()
    {
        event_stepped = false;
        event_stepbegin = false;
        lowerBodyState = LowerBodyState.STEP;
        ground_boost_now = false;

        // normalise input direction
        Vector3 inputDirection = new Vector3(_input.move.x, 0.0f, _input.move.y).normalized;

        stepDirection = determineStepDirection(inputDirection);

        float steptargetdegree = degreeFromStepDirection(stepDirection) + _cinemachineTargetYaw;
        float stepmotiondegree = Mathf.Repeat(steptargetdegree - transform.eulerAngles.y + 180.0f, 360.0f) - 180.0f;



        if (stepmotiondegree <= 45.0f && stepmotiondegree >= -45.0f)
            stepMotion = StepMotion.FORWARD;
        else if (stepmotiondegree > -135.0f && stepmotiondegree < -45.0f)
            stepMotion = StepMotion.LEFT;
        else if (stepmotiondegree < 135.0f && stepmotiondegree > 45.0f)
            stepMotion = StepMotion.RIGHT;
        else// if (stepmotiondegree >= 135.0f || stepmotiondegree <= -135.0f)
            stepMotion = StepMotion.BACKWARD;



        switch (stepMotion)
        {
            case StepMotion.LEFT:
                _animator.CrossFadeInFixedTime(_animIDStep_Left, 0.25f, 0);
                steptargetrotation = steptargetdegree + 90.0f;
                break;
            case StepMotion.BACKWARD:
                _animator.CrossFadeInFixedTime(_animIDStep_Back, 0.25f, 0);
                steptargetrotation = steptargetdegree + 180.0f;
                break;
            case StepMotion.RIGHT:
                _animator.CrossFadeInFixedTime(_animIDStep_Right, 0.25f, 0);
                steptargetrotation = steptargetdegree - 90.0f;
                break;
            default:
                //case StepMotion.FORWARD:
                _animator.CrossFadeInFixedTime(_animIDStep_Front, 0.25f, 0);
                steptargetrotation = steptargetdegree;
                break;
        }

        stepremain = robotParameter.StepLimit;

        intend_animator_speed = 1.0f;

        if (Sword != null)
            Sword.emitting = false;

        // 射撃中だった場合に備えて
        if (twohanded)
        {
            _animator.CrossFadeInFixedTime(ChooseDualwieldStandMotion(), 0.5f, 2);
        }

        StartMirage(10);
    }
    private void JumpAndGravity()
    {
        if (Grounded)
        {
            // stop our velocity dropping infinitely when grounded
            if (_verticalVelocity < 0.0f)
            {
                _verticalVelocity = -2f;
            }

        }
        else
        {

        }

        // apply gravity over time if under terminal (multiply by delta time twice to linearly speed up over time)
        //if (_verticalVelocity < _terminalVelocity)
        {
            _verticalVelocity = Mathf.Max(_verticalVelocity + robotParameter.Gravity * Time.deltaTime, -robotParameter.TerminalVelocity);
        }
    }

    private void OnGrounded()
    {
        event_grounded = true;
    }
    private void OnJumped()
    {
        event_jumped = true;
    }

    private void OnStepped()
    {
        event_stepped = true;
    }

    private void OnStepBegin()
    {
        if (!event_stepbegin)
        {
            event_stepbegin = true;
            audioSource.PlayOneShot(audioClip_Step);
        }
    }
    private void OnDashed()
    {
        event_dashed = true;
    }
    private void OnKnockbacked()
    {
        event_knockbacked = true;
    }
    private void OnGetup()
    {
        event_getup = true;
    }

    private void OnDowned()
    {
        event_downed = true;
    }


    private void OnSlashEnd()
    {
        event_slash = true;
    }

    private void OnSlashBegin()
    {
        Sword.slashing = true;
    }

    private void OnDropFromAir()
    {
        _verticalVelocity = -robotParameter.TerminalVelocity/2.0f;
    }

    private void OnSwingBegin()
    {
        event_swing = true;
    }
    private void OnAcceptNextSlash()
    {
        event_acceptnextslash = true;
    }

    private static float ClampAngle(float lfAngle, float lfMin, float lfMax)
    {
        if (lfAngle < -360f) lfAngle += 360f;
        if (lfAngle > 360f) lfAngle -= 360f;
        return Mathf.Clamp(lfAngle, lfMin, lfMax);
    }


    private void OnDrawGizmosSelected()
    {
        Color transparentGreen = new Color(0.0f, 1.0f, 0.0f, 0.35f);
        Color transparentRed = new Color(1.0f, 0.0f, 0.0f, 0.35f);

        if (Grounded) Gizmos.color = transparentGreen;
        else Gizmos.color = transparentRed;

        if (lowerBodyState == LowerBodyState.DOWN)
            Gizmos.DrawSphere(
          new Vector3(transform.position.x, transform.position.y + 3.4f, transform.position.z),
          GroundedRadius);
        else
            // when selected, draw a gizmo in the position of, and matching radius of, the grounded collider
            Gizmos.DrawSphere(
                transform.TransformPoint(_controller.center) + new Vector3(0.0f, GroundedOffset, 0.0f),
                GroundedRadius);
    }

    private void OnFootStep(AnimationEvent animationEvent)
    {
        audioSource.PlayOneShot(audioClip_Walk);
    }




    public class Transform2
    {
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 localScale;

        public Vector3 TransformPoint(Vector3 p)
        {
            Vector3 scaled = p;

            scaled.Scale(localScale);

            return rotation * scaled + position;
        }

        public Vector3 InverseTransformPoint(Vector3 p)
        {
            Vector3 sub = p - position;

            Vector3 rot = Quaternion.Inverse(rotation) * sub;

            return new Vector3(rot.x / localScale.x, rot.y / localScale.y, rot.z / localScale.z);
        }

        public Transform2(Transform transform)
        {
            position = transform.position;
            rotation = transform.rotation;
            localScale = transform.localScale;
        }

        public Transform2() { }
    }

    static public Vector3 GetCenterFromTransform(Transform2 _transform)
    {
        return _transform.TransformPoint(new Vector3(0, 3.805078f, 0));
    }

    public Vector3 GetCenter()
    {
        return GetCenterFromTransform(new Transform2(transform));
    }

    public Vector3 GetPredictedTargetedPosition(Vector3 shotPosition, float bulletSpeed)
    {
        Vector3 predictedPosition = VectorUtil.LinePrediction(shotPosition, virtual_targeted_position, prev_virtual_targeted_position, bulletSpeed / Time.deltaTime);

        Vector3 org_pos = virtual_targeted_position;
        RaycastHit raycastHit;
        Vector3 dir = (predictedPosition - org_pos).normalized;
        bool hit = Physics.Raycast(org_pos, dir, out raycastHit, float.MaxValue, WorldManager.layerPattern_Building);

        if (hit && (predictedPosition - org_pos).magnitude > raycastHit.distance-_controller.height/2 * transform.localScale.y)
        {
            return org_pos+ dir*(raycastHit.distance - _controller.height / 2 * transform.localScale.y);
        }
        else
            return predictedPosition;
    }

    private Vector3 GetFinalTargetingPosition(RobotController target,Weapon weapon)
    {
        return target.GetCurrentTargetedPosition();
        //if (weapon == null)
        //{
        //    return target.GetCurrentTargetedPosition();
        //}

        //if (weapon == shoulderWeapon)
        //{
        //    return target.GetFinalTargetedPosition(GetCenter(), shoulderWeapon.projectile_speed);
        //}
        //else
        //{
        //    return target.GetFinalTargetedPosition(aimingBase.transform.position, rightWeapon.projectile_speed);
        //}
    }

    public Vector3 GetCurrentTargetedPosition()
    {
        return virtual_targeted_position;
    }

    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        hitNormal = hit.normal;
    }

    void MoveAccordingTerrain(Vector3 velocity)
    {
        if (Grounded)
        {
            if (velocity.y <= 0.0f)
            {
                if (Vector3.Angle(Vector3.up, hitNormal) < _controller.slopeLimit)
                {

                    Vector3 newVelocity = velocity;

                    newVelocity.y = 0.0f;

                    Quaternion q = Quaternion.FromToRotation(Vector3.up, hitNormal);

                    newVelocity = q * newVelocity;
                    newVelocity.y += velocity.y;

                    if (newVelocity.y < 0.0f)
                        _controller.Move(newVelocity);
                    else
                        _controller.Move(velocity);
                }
                else
                    _controller.Move(velocity);
            }
            else
            {
                _controller.Move(velocity);
            }
        }
        else
        {
            _controller.Move(velocity);
        }
    }

    void OnSubFireAnim()
    {
        event_subfired = true;
    }

    void OnAnimFire()
    {
        event_fired = true;
    }

    void OnRollingFire()
    {
        event_rollingfired = true;
    }

    void OnHeavyFire()
    {
        event_heavyfired = true;
        backblast_processed = false;
    }

    void DoMainFire(float angle, bool quick)
    {
        if (rightWeapon.heavy)
        {
            animator.Play("HeavyFire", 2, 0.0f); //2重にしてるのは、モーション中に着地した場合に備えて（レイヤー0だけだとバグる）

            //_input.subfire = false;

            if (lowerBodyState != LowerBodyState.STEP)
                ground_boost_now = false; // ステップから他の状態遷移でクリアしてないので、滑り撃ち処理の判定のためにここでクリア

            if (lowerBodyState == LowerBodyState.AIR || lowerBodyState == LowerBodyState.DASH || lowerBodyState == LowerBodyState.AIRROTATE)
            {
                lowerBodyState = LowerBodyState.AIRHEAVYFIRE;
            }
            else
            {
                lowerBodyState = LowerBodyState.HEAVYFIRE;
            }

            upperBodyState = UpperBodyState.HEAVYFIRE;
            event_heavyfired = false;
            _animator.CrossFadeInFixedTime(_animIDHeavyFire, 0.25f, 0);
            intend_animator_speed = 1.0f;
            backblast_processed = true;
        }
        else
        {
            upperBodyState = UpperBodyState.FIRE;

            if (lowerBodyState != LowerBodyState.STEP)
                ground_boost_now = false; // ステップから他の状態遷移でクリアしてないので、滑り撃ち処理の判定のためにここでクリア

            if (twohanded)
            {
                if(rightWeapon.dualwielded)
                    animator.Play("Fire8", 2, 0.0f);
                else
                    animator.Play(gatling ? "Fire5" : (carrying_weapon ? "Fire3" : "Fire2"), 2, 0.0f);
            }
            else
            {
                if (rightWeapon.wrist_equipped)
                    animator.Play("Fire4", 1, 0.0f);
                else if (rightWeapon.shottype == Weapon.ShotType.LASER)
                    animator.Play("Fire7", 1, 0.0f);
                else
                    animator.Play("Fire", 1, 0.0f);
            }

            if (angle > firing_angle_effective() || (lowerBodyState == LowerBodyState.STEP && ground_boost_now))
            {
                if (lowerBodyState == LowerBodyState.AIR || lowerBodyState == LowerBodyState.DASH || lowerBodyState == LowerBodyState.AIRROTATE)
                {
                    lowerBodyState = LowerBodyState.AIRFIRE;
                    _animator.CrossFadeInFixedTime(_animIDAir, 0.5f, 0);
                }
                else
                {
                    lowerBodyState = LowerBodyState.FIRE;
                    _animator.CrossFadeInFixedTime(_animIDStand, 0.5f, 0);
                }
                intend_animator_speed = 1.0f;
            }

            event_fired = false;
        }


        if (quick)
            firing_multiplier = 3.0f;
        else
        {
            if (rightWeapon != null)
                firing_multiplier = rightWeapon.firing_multiplier;
            else
                firing_multiplier = 1.0f;

            if (robotParameter.itemFlag.HasFlag(ItemFlag.QuickDraw))
            {
                firing_multiplier *= 1.5f;
            }
        }

        animator.SetFloat("FiringSpeed", firing_multiplier);
        StartSeeking(firing_multiplier);
        fire_done = false;
        rollingfire_followthrough = false;
        quickdraw_followthrough = quick;
        rightWeapon.ResetCycle();
        fire_dispatch_triggerhold = fire_dispatch_triggerhold_max;
    }

    public float firing_angle_effective()
    {
        if (rightWeapon == null)
            return 0.0f;
        else if (robotParameter.itemFlag.HasFlag(ItemFlag.TrackingSystem))
            return rightWeapon.firing_angle + 40.0f;
        else
            return rightWeapon.firing_angle;
    }

    bool AcceptMainFire(float angle)
    {
        if (rightWeapon != null)
        {
            if (fire_dispatch && ringMenuDir == RingMenuDir.Center)
            {
                DoMainFire(angle, false);
                return true;
            }
        }
        return false;
    }
    void AcceptSubFire()
    {
        if (shoulderWeapon != null)
        {
            if (_input.subfire)
            {
                //_input.subfire = false;

                if (lowerBodyState != LowerBodyState.STEP)
                    ground_boost_now = false; // ステップから他の状態遷移でクリアしてないので、滑り撃ち処理の判定のためにここでクリア

                if (lowerBodyState == LowerBodyState.AIR || lowerBodyState == LowerBodyState.DASH || lowerBodyState == LowerBodyState.AIRROTATE)
                {
                    lowerBodyState = LowerBodyState.AIRSUBFIRE;
                }
                else
                {
                    lowerBodyState = LowerBodyState.SUBFIRE;
                }

                upperBodyState = UpperBodyState.SUBFIRE;
                event_subfired = false;
                fire_done = false;
                shoulderWeapon.ResetCycle();
                _animator.CrossFadeInFixedTime(_animIDSubFire, 0.25f, 0);
                intend_animator_speed = 1.0f;
                firing_multiplier = shoulderWeapon.firing_multiplier;
                animator.SetFloat("FiringSpeed", firing_multiplier);
                
                animator.Play("SubFire", 2, 0.0f);
                
				StartSeeking(firing_multiplier);
            }
        }
    }
    void AcceptDash(bool canceling)
    {
        if (upperBodyState != UpperBodyState.STAND)
        {
            if (robotParameter.itemFlag.HasFlag(ItemFlag.NextDrive) && !prev_sprint)
            {
                canceling = true;
            }
            else
                return;
        }

        if ((_input.sprint || (_input.sprint_once && !sprint_once_consumed)) && (!canceling || ConsumeBoost(80)) )
        {
            if (ConsumeBoost(4))
            {
                nextdrive = canceling;

                if (nextdrive)
                {
                    stepremain = 30;
                    nextdrive_free_boost = 30;
                }
                else
                {
                    stepremain = 0;
                    nextdrive_free_boost = 0;
                }

                sprint_once_consumed = true;

                if (robotParameter.itemFlag.HasFlag(ItemFlag.NextDrive))
                {
                    upperBodyState = UpperBodyState.STAND;
                    fire_followthrough = 0;
                }

                // normalise input direction
                Vector3 inputDirection = new Vector3(_input.move.x, 0.0f, _input.move.y).normalized;

                // note: Vector2's != operator uses approximation so is not floating point error prone, and is cheaper than magnitude
                // if there is a move input rotate player when the player is moving
                if (_input.move != Vector2.zero)
                {
                    _targetRotation = Mathf.Atan2(inputDirection.x, inputDirection.z) * Mathf.Rad2Deg +
                                        _cinemachineTargetYaw;
                }

                float degree = Mathf.DeltaAngle(transform.eulerAngles.y, _targetRotation);

                if (degree < robotParameter.RotateSpeed && degree > -robotParameter.RotateSpeed)
                {
                    lowerBodyState = LowerBodyState.DASH;
                    _animator.CrossFadeInFixedTime(_animIDDash, 0.25f, 0);
                    event_dashed = false;

                    if (robotParameter.itemFlag.HasFlag(ItemFlag.AgileBooster))
                    {
                        _speed = robotParameter.AirDashSpeed * 2;
                    }
                    //旧エアロジャマー
                    //if (robotParameter.itemFlag.HasFlag(ItemFlag.AeroJammer))
                    //{
                    //    StartMirage(10);
                    //}
                }
                else
                {
                    lowerBodyState = LowerBodyState.AIRROTATE;
                }

                intend_animator_speed = 1.0f;

                if (Sword != null)
                    Sword.emitting = false;

                // 射撃中だった場合に備えて
                if (twohanded)
                {
                    _animator.CrossFadeInFixedTime(ChooseDualwieldStandMotion(), 0.5f, 2);
                }
            }
        }
    }

    bool sprint_once_consumed = false;
    void AcceptStep(bool canceling)
    {
        if (upperBodyState != UpperBodyState.STAND)
        {
            if (robotParameter.itemFlag.HasFlag(ItemFlag.ExtremeSlide) && !prev_sprint)
            {
                canceling = true;
            }
            else
                return;
        }

        if (
            (_input.sprint || (_input.sprint_once && !sprint_once_consumed))
            ) 
        {
            bool step_accepted = false;

            if(!canceling)
            {
                step_accepted = true;
                extreme_slide_now = false;
            }
            else if(ConsumeBoost(80))
            {
                step_accepted = true;
                extreme_slide_now = true;
            }

            if (step_accepted)
            {
                sprint_once_consumed = true;

                if (robotParameter.itemFlag.HasFlag(ItemFlag.ExtremeSlide))
                {
                    upperBodyState = UpperBodyState.STAND;
                    fire_followthrough = 0;
                }

                StartStep();

                if (robotParameter.itemFlag.HasFlag(ItemFlag.AgileBooster))
                {
                    _speed = robotParameter.StepSpeed * 2;
                }
                else
                { 
                    _speed = robotParameter.StepSpeed;
                }
                if (extreme_slide_now)
                    _speed *= 1.5f;
            }
        }
    }

    void DoDashSlash(bool combo)
    {
        lowerBodyState = LowerBodyState.SLASH_DASH;
        upperBodyState = UpperBodyState.SLASH_DASH;
        subState_Slash = SubState_Slash.DashSlash;
        event_stepbegin = event_stepped = false;
        _animator.CrossFadeInFixedTime(Sword.slashMotionInfo[subState_Slash]._animID[0], 0.0f, 0);

        if(combo)
            intend_animator_speed = 1.0f;
        else
            intend_animator_speed = 0.5f;

        stepremain = Sword.motionProperty[subState_Slash].DashDuration;
        combo_reserved = false;
        Sword.slashing = false;
        slash_followthrough = -1;
        Sword.emitting = true;
        Sword.sweep = false;
        event_swing = false;

        // DashSlashに遷移する前にslashingがtrueになることがあるので
        Sword.damage = Sword.slashMotionInfo[SubState_Slash.DashSlash].damage[0];
        Sword.knockBackType = KnockBackType_Deal.KnockUp;

        StartSeeking();
        if (Target_Robot != null)
        {
            dashslash_offset = (GetCenter() - GetFinalTargetingPosition(Target_Robot,null));

            dashslash_offset.y = 0.0f;

            dashslash_offset = Quaternion.AngleAxis(45, new Vector3(0.0f, 1.0f, 0.0f)) * dashslash_offset;

            Vector3 targetPos = GetFinalTargetingPosition(Target_Robot,null) + dashslash_offset.normalized * (Sword.motionProperty[SubState_Slash.DashSlash].SlashDistance * transform.lossyScale.x * 0.75f);

            Vector3 target_dir = targetPos - GetCenter();

            _targetRotation = Mathf.Atan2(target_dir.x, target_dir.z) * Mathf.Rad2Deg;

            float rotation = _targetRotation;

            // rotate to face input direction relative to camera position
            transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);
        }
    }

    bool AcceptDashSlash()
    {
        if (Sword != null && robotParameter.itemFlag.HasFlag(ItemFlag.DashSlash) && Sword.can_dash_slash)
        {
            ringMenu_Up_RMB_available = true;

            if (slash_dispatch && ringMenuDir == RingMenuDir.Up && ConsumeSlash())
            {
                DoDashSlash(false);

                return true;
            }
        }

        return false;
    }

    bool AcceptJumpSlash()
    {
        if (Sword != null && robotParameter.itemFlag.HasFlag(ItemFlag.JumpSlash) && Sword.can_jump_slash)
        {
            ringMenu_Down_RMB_available = true;

            if (slash_dispatch && ringMenuDir == RingMenuDir.Down && ConsumeSlash())
            {
                if (Target_Robot != null)
                {
                    Vector3 target_dir = GetFinalTargetingPosition(Target_Robot,null) - GetCenter();

                    _targetRotation = Mathf.Atan2(target_dir.x, target_dir.z) * Mathf.Rad2Deg;

                    float rotation = _targetRotation;

                    // rotate to face input direction relative to camera position
                    transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);
                }

                event_jumped = false;
                lowerBodyState = LowerBodyState.JumpSlash_Jump;
                upperBodyState = UpperBodyState.JumpSlash_Jump;
                _animator.CrossFadeInFixedTime(Sword.slashMotionInfo[SubState_Slash.JumpSlash_Jump]._animID[0], 0.0f, 0);
                combo_reserved = false;
                jumpslash_end_forward = false;
                jumpslash_as_lowerslash = false;
                Sword.emitting = true;
                Sword.sweep = false;
                StartSeeking();

                intend_animator_speed = 0.75f;
                return true;
            }
        }

        return false;
    }

    bool AcceptSweep()
    {
        if (Sword != null && robotParameter.itemFlag.HasFlag(ItemFlag.HorizonSweep))
        {
            ringMenu_Left_RMB_available = true;
            ringMenu_Right_RMB_available = true;

            if (slash_dispatch && (ringMenuDir == RingMenuDir.Left || ringMenuDir == RingMenuDir.Right) && ConsumeSlash())
            {
                if (Target_Robot != null)
                {
                    Vector3 target_dir = GetFinalTargetingPosition(Target_Robot,null) - GetCenter();

                    _targetRotation = Mathf.Atan2(target_dir.x, target_dir.z) * Mathf.Rad2Deg;

                    float rotation = _targetRotation;
  
                    Quaternion look = Quaternion.LookRotation(target_dir, Vector3.up);

                    float rotation_pitch = Mathf.Clamp(Mathf.DeltaAngle(0.0f, look.eulerAngles.x), -seedSlash_PitchLimit, seedSlash_PitchLimit);

                    // rotate to face input direction relative to camera position
                    transform.rotation = Quaternion.Euler(rotation_pitch, rotation, 0.0f);
                }

                event_slash = false;
                event_acceptnextslash = false;
                lowerBodyState = LowerBodyState.SWEEP;
                upperBodyState = UpperBodyState.SWEEP;

                if (ringMenuDir == RingMenuDir.Left)
                {
                    _animator.CrossFadeInFixedTime(_animIDSweep_Left, 0.0f, 0);
                }
                else
                {
                    _animator.CrossFadeInFixedTime(_animIDSweep_Right, 0.0f, 0);
                }

                Sword.emitting = true;
                Sword.sweep = true;
                Sword.damage = 100;

                if(robotParameter.itemFlag.HasFlag(ItemFlag.SeedOfArts))
                    Sword.knockBackType = KnockBackType_Deal.Aerial;
                else
                    Sword.knockBackType = KnockBackType_Deal.Normal;
                
                StartSeeking();

                intend_animator_speed = 1.0f;
                return true;
            }
        }

        return false;
    }

    bool AcceptRollingShoot()
    {
        bool start = false;

        if (rightWeapon != null)
        {
            if (robotParameter.itemFlag.HasFlag(ItemFlag.RollingShoot))
            {
                ringMenu_Left_LMB_available = true;
                ringMenu_Right_LMB_available = true;

                if (fire_dispatch && (ringMenuDir == RingMenuDir.Left || ringMenuDir == RingMenuDir.Right) && ConsumeShoot())
                {
                    if (rightWeapon.heavy)
                    {
                        if (lowerBodyState != LowerBodyState.STEP && lowerBodyState != LowerBodyState.HEAVYFIRE)
                            ground_boost_now = false; // ステップから他の状態遷移でクリアしてないので、滑り撃ち処理の判定のためにここでクリア

                        if (!Grounded)
                        {
                            lowerBodyState = LowerBodyState.AIRROLLINGHEAVYFIRE;
                        }
                        else
                        {
                            lowerBodyState = LowerBodyState.ROLLINGHEAVYFIRE;
                        }

                        upperBodyState = UpperBodyState.ROLLINGHEAVYFIRE;

                        if (ringMenuDir == RingMenuDir.Left)
                        {
                            stepMotion = StepMotion.LEFT;

                            animator.Play(_animIDRollingFire3_Left, 0, 0.0f);
                        }
                        else
                        {
                            stepMotion = StepMotion.RIGHT;

                            animator.Play(_animIDRollingFire3_Right, 0, 0.0f);
                        }

                        //animator.Play("HeavyFire", 2, 0.0f);
                        intend_animator_speed = 1.0f;

                        animator.SetFloat("FiringSpeed", 1.0f);

                        StartSeeking();
                        event_heavyfired = false;
                        event_rollingfired = false;
                        rightWeapon.ResetCycle();
                        fire_dispatch_triggerhold = fire_dispatch_triggerhold_max;
                        fire_done = false;
                        backblast_processed = true;
                        start = true;
                    }
                    else
                    {
                        if (lowerBodyState != LowerBodyState.STEP && lowerBodyState != LowerBodyState.FIRE)
                            ground_boost_now = false; // ステップから他の状態遷移でクリアしてないので、滑り撃ち処理の判定のためにここでクリア

                        if (!Grounded)
                        {
                            lowerBodyState = LowerBodyState.AIRROLLINGFIRE;
                        }
                        else
                        {
                            lowerBodyState = LowerBodyState.ROLLINGFIRE;
                        }

                        upperBodyState = UpperBodyState.ROLLINGFIRE;

                        if (ringMenuDir == RingMenuDir.Left)
                        {
                            stepMotion = StepMotion.LEFT;

                            if (carrying_weapon)
                            {
                                animator.Play(_animIDRollingFire2_Left, 0, 0.0f);
                                animator.Play("Fire3", 2, 0.0f);
                            }
                            else if (gatling)
                            {
                                animator.Play(_animIDRollingFire4_Left, 0, 0.0f);
                                animator.Play("Fire5", 2, 0.0f);
                            }
                            else if(rightWeapon != null && rightWeapon.dualwielded)
                            {
                                animator.Play(_animIDRollingFire5_Left, 0, 0.0f);
                                animator.Play("Fire8", 2, 0.0f);
                            }
                            else
                                animator.Play(_animIDRollingFire_Left, 0, 0.0f);
                        }
                        else
                        {
                            stepMotion = StepMotion.RIGHT;

                            if (carrying_weapon)
                            {
                                animator.Play(_animIDRollingFire2_Right, 0, 0.0f);
                                animator.Play("Fire3", 2, 0.0f);
                            }
                            else if (gatling)
                            {
                                animator.Play(_animIDRollingFire4_Right, 0, 0.0f);
                                animator.Play("Fire5", 2, 0.0f);
                            }
                            else if (rightWeapon != null && rightWeapon.dualwielded)
                            {
                                animator.Play(_animIDRollingFire5_Right, 0, 0.0f);
                                animator.Play("Fire8", 2, 0.0f);
                            }
                            else
                                animator.Play(_animIDRollingFire_Right, 0, 0.0f);
                        }

                        //_animator.CrossFadeInFixedTime(_animIDRollingFire_Left, 0.25f, 0);
                        intend_animator_speed = 1.0f;

                        if(rightWeapon.shottype == Weapon.ShotType.LASER)
                            animator.SetFloat("FiringSpeed", 0.5f);
                        else
                            animator.SetFloat("FiringSpeed", 1.0f);

                        StartSeeking();
                        event_fired = false;
                        event_rollingfired = false;
                        fire_done = false;
                        rightWeapon.ResetCycle();
                        fire_dispatch_triggerhold = fire_dispatch_triggerhold_max;

                        start = true;
                    }
                }
            }
        }

        return start;
    }

    bool AcceptSnipeShoot()
    {
        bool start = false;

        if (rightWeapon != null)
        {
            if (robotParameter.itemFlag.HasFlag(ItemFlag.SteadyShoot))
            {
                ringMenu_Down_LMB_available = true;

                if (fire_dispatch && (ringMenuDir == RingMenuDir.Down) && ConsumeShoot())
                {
                    if (rightWeapon.heavy)
                    {
                        if (!Grounded)
                        {
                            lowerBodyState = LowerBodyState.AIRSTEADYHEAVYFIRE;
                        }
                        else
                        {
                            lowerBodyState = LowerBodyState.STEADYHEAVYFIRE;
                        }

                        upperBodyState = UpperBodyState.STEADYHEAVYFIRE;

                        animator.Play(_animIDSnipeFire3, 0, 0.0f);

                        //animator.Play("HeavyFire", 2, 0.0f);
                        intend_animator_speed = 1.0f;

                        //if (robotParameter.itemFlag.HasFlag(ItemFlag.QuickDraw))
                            animator.SetFloat("FiringSpeed", 1.5f);
                        //else
                        //    animator.SetFloat("FiringSpeed", 1.0f);

                        StartSeeking();
                        event_heavyfired = false;
                        rightWeapon.ResetCycle();
                        fire_dispatch_triggerhold = fire_dispatch_triggerhold_max;
                        fire_done = false;
                        backblast_processed = true;
                        start = true;
                    }
                    else
                    {

                        if (!Grounded)
                        {
                            lowerBodyState = LowerBodyState.AIRSTEADYFIRE;
                        }
                        else
                        {
                            lowerBodyState = LowerBodyState.STEADYFIRE;
                        }

                        upperBodyState = UpperBodyState.STEADYFIRE;

                        if (carrying_weapon)
                        {
                            animator.Play(_animIDSnipeFire2, 0, 0.0f);
                            animator.Play("Fire3", 2, 0.0f);
                        }
                        else if (gatling)
                        {
                            animator.Play(_animIDSnipeFire4, 0, 0.0f);
                            animator.Play("Fire5", 2, 0.0f);
                        }
                        else
                        {
                            animator.Play(_animIDSnipeFire, 0, 0.0f);
                            animator.Play(_animIDSnipeFire, 2, 0.0f);
                        }

                        //_animator.CrossFadeInFixedTime(_animIDRollingFire_Left, 0.25f, 0);
                        intend_animator_speed = 1.0f;

                        //if (robotParameter.itemFlag.HasFlag(ItemFlag.QuickDraw))
                            animator.SetFloat("FiringSpeed", 1.5f);
                        //else
                        //    animator.SetFloat("FiringSpeed", 1.0f);

                        StartSeeking();
                        event_fired = false;
                        fire_done = false;
                        rightWeapon.ResetCycle();
                        fire_dispatch_triggerhold = fire_dispatch_triggerhold_max;
                        start = true;
                    }

                    if (Sword != null)
                        Sword.emitting = false;
                }
            }
        }

        return start;
    }

    void AcceptSlash()
    {
        if (slash_dispatch && ringMenuDir == RingMenuDir.Center)
        {
            bool aerial_slash = false;
            float dist = 0.0f;
            if (Target_Robot != null)
            {
                if (robotParameter.itemFlag.HasFlag(ItemFlag.IaiSlash) && !Target_Robot.Grounded && !(Target_Robot.lowerBodyState == LowerBodyState.DOWN || Target_Robot.lowerBodyState == LowerBodyState.GETUP))
                    aerial_slash = true;

                dist = Vector3.Distance(Target_Robot.GetCenter(), GetCenter());
            }

            bool voidshift = false;

            if (robotParameter.itemFlag.HasFlag(ItemFlag.RapidStream) && dist >= voidshift_limit_distance)
            {
                voidshift = true;
            }

            if (robotParameter.itemFlag.HasFlag(ItemFlag.SeedOfArts))
            {
                if (voidshift)
                {
                    lowerBodyState = LowerBodyState.VOIDSHIFT;
                    upperBodyState = UpperBodyState.VOIDSHIFT;
                }
                else
                {
                    lowerBodyState = LowerBodyState.SLASH_DASH;
                    upperBodyState = UpperBodyState.SLASH_DASH;
                }

                if (_input.move.x == 0.0f)
                    subState_Slash = SubState_Slash.AirSlashSeed;
                else
                {
                    subState_Slash = SubState_Slash.SlideSlashSeed;

                    if (_input.move.x > 0.0f)
                        stepDirection = StepDirection.RIGHT;
                    else
                        stepDirection = StepDirection.LEFT;
                }

                event_stepbegin = event_stepped = false;
                _animator.CrossFadeInFixedTime(Sword.slashMotionInfo[subState_Slash]._animID[0], 0.0f, 0);
                intend_animator_speed = 0.0f;
                stepremain = Sword.motionProperty[subState_Slash].DashDuration;
                combo_reserved = false;
                Sword.emitting = true;
                Sword.sweep = false;
                StartSeeking();
                if (Target_Robot != null)
                {
                    Vector3 target_dir = GetFinalTargetingPosition(Target_Robot,null) - GetCenter();

                    _targetRotation = Mathf.Atan2(target_dir.x, target_dir.z) * Mathf.Rad2Deg;

                    float rotation = _targetRotation;

                    // rotate to face input direction relative to camera position
                    transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);
                }
                Grounded = false;
            }
            else
            {
                if (Grounded && !aerial_slash && !voidshift)
                {

                    if (Target_Robot != null)
                    {
                        Vector3 target_dir = GetFinalTargetingPosition(Target_Robot,null) - GetCenter();

                        _targetRotation = Mathf.Atan2(target_dir.x, target_dir.z) * Mathf.Rad2Deg;

                        float rotation = _targetRotation;

                        // rotate to face input direction relative to camera position
                        transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);
                    }

                    if (lowerBodyState == LowerBodyState.STAND || lowerBodyState == LowerBodyState.WALK)
                    {
                        if (voidshift)
                        {
                            lowerBodyState = LowerBodyState.VOIDSHIFT;
                            upperBodyState = UpperBodyState.VOIDSHIFT;
                        }
                        else
                        {
                            lowerBodyState = LowerBodyState.SLASH_DASH;
                            upperBodyState = UpperBodyState.SLASH_DASH;
                        }
                        subState_Slash = SubState_Slash.GroundSlash;
                        event_stepbegin = event_stepped = false;
                        _animator.CrossFadeInFixedTime(_animIDStep_Front, 0.0f, 0);
                        stepremain = Sword.motionProperty[subState_Slash].DashDuration;
                        combo_reserved = false;
                        Sword.emitting = true;
                        Sword.sweep = false;
                        StartSeeking();
                    }
                    else
                    {
                        if (voidshift)
                        {
                            lowerBodyState = LowerBodyState.VOIDSHIFT;
                            upperBodyState = UpperBodyState.VOIDSHIFT;
                        }
                        else
                        {
                            lowerBodyState = LowerBodyState.SLASH_DASH;
                            upperBodyState = UpperBodyState.SLASH_DASH;
                        }
                        subState_Slash = SubState_Slash.QuickSlash;
                        event_stepbegin = event_stepped = false;
                        _animator.CrossFadeInFixedTime(_animIDStep_Front, 0.0f, 0);
                        stepremain = Sword.motionProperty[subState_Slash].DashDuration;
                        combo_reserved = false;
                        Sword.emitting = true;
                        Sword.sweep = false;
                        StartSeeking();
                    }
                    intend_animator_speed = 1.0f;
                }
                else
                {
                    if (voidshift)
                    {
                        lowerBodyState = LowerBodyState.VOIDSHIFT;
                        upperBodyState = UpperBodyState.VOIDSHIFT;
                    }
                    else
                    {
                        lowerBodyState = LowerBodyState.SLASH_DASH;
                        upperBodyState = UpperBodyState.SLASH_DASH;
                    }
                    subState_Slash = SubState_Slash.AirSlash;
                    event_stepbegin = event_stepped = false;
                    _animator.CrossFadeInFixedTime(Sword.slashMotionInfo[subState_Slash]._animID[0], 0.0f, 0);
                    intend_animator_speed = 0.0f;
                    stepremain = Sword.motionProperty[subState_Slash].DashDuration;
                    combo_reserved = false;
                    Sword.emitting = true;
                    Sword.sweep = false;
                    StartSeeking();
                    if (Target_Robot != null)
                    {
                        Vector3 target_dir = GetFinalTargetingPosition(Target_Robot,null) - GetCenter();

                        _targetRotation = Mathf.Atan2(target_dir.x, target_dir.z) * Mathf.Rad2Deg;

                        float rotation = _targetRotation;

                        // rotate to face input direction relative to camera position
                        transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);
                    }
                    Grounded = false;
                }
            }
        }
    }

    public override void OnPause()
    {
        paused = true;
    }

    public override void OnUnpause()
    {
        paused = false;
    }

    private void OnDestroy()
    {
        WorldManager.current_instance.pausables.Remove(this);
    }
    public void DoHitStop(int time)
    {
        if (hitstop_timer == 0)
        {
        }

        hitstop_timer = time;
    }
    public void DoHitSlow(int time)
    {
        if (hitslow_timer == 0)
        {
        }

        hitslow_timer = time;
    }
    [System.Serializable]
    public class RobotParameter
    {
        public GameObject rweapon_prefab = null;
        public GameObject lweapon_prefab = null;
        public GameObject subweapon_prefab = null;
        public bool dualwield_lightweapon = false;
        public ItemFlag itemFlag = 0;

        public int Cost = 100;
        public int MaxHP = 500;
        public int Boost_Max = 200;
        public int BoostRegenDelay = 15;
        public int BoostRegen = 12;

        public float MoveSpeed = 2.0f;
        public float StepSpeed = 5.335f;
        public float AirDashSpeed = 5.335f;
        public int StepLimit = 30;
        public float GroundSpeed = 1.0f;
        public float StepGroundSpeed = 1.0f;
        public float JumpSpeed = 1.0f;

        public float RotateSpeed = 0.2f;
        public float DashRotateSpeed = 0.05f;
        public float AirDashRotateSpeed = 0.05f;
        public float AirMoveSpeed = 1.0f;
        public float SpeedChangeRate = 10.0f;
        public float Gravity = -15.0f;
        public float TerminalVelocity = 53.0f;
        public float AscendingVelocity = 20.0f;
        public float AscendingAccelerate = 1.8f;
        public float KnockbackSpeed = 30.0f;
        public float InfightCorrectSpeed = 30.0f;
    }

    public RobotParameter robotParameter;

    void ArmWeapon()
    {
        if (robotParameter.rweapon_prefab != null)
        {
            GameObject playerrweapon_r = GameObject.Instantiate(robotParameter.rweapon_prefab);

            rightWeapon = playerrweapon_r.GetComponent<Weapon>();

            playerrweapon_r.transform.parent = RHand.transform;
            playerrweapon_r.transform.localScale = new Vector3(1, 1, 1);

            if (rightWeapon.wrist_equipped)
            {
                playerrweapon_r.transform.localPosition = new Vector3(-0.00892f, -0.00069f, 0.00044f);
                playerrweapon_r.transform.localEulerAngles = new Vector3(-90, 0, -90);
            }
            else
            {
                playerrweapon_r.transform.localPosition = new Vector3(0.0004f, 0.0072f, 0.004f);
                playerrweapon_r.transform.localEulerAngles = new Vector3(-90, 0, 180);
            }

            if (playerrweapon_r.GetComponent<Weapon>().dualwielded)
            {
                GameObject playerweapon_l = GameObject.Instantiate(robotParameter.rweapon_prefab);

                playerweapon_l.transform.parent = LHand.transform;
                playerweapon_l.transform.localPosition = new Vector3(-0.0004f, 0.0072f, 0.004f);
                playerweapon_l.transform.localEulerAngles = new Vector3(-90, 0, 180);
                playerweapon_l.transform.localScale = new Vector3(1, 1, 1);

                playerweapon_l.GetComponent<Weapon>().this_is_slave = true;
                playerweapon_l.GetComponent<Weapon>().another = playerrweapon_r.GetComponent<Weapon>();

                playerrweapon_r.GetComponent<Weapon>().this_is_slave = false;
                playerrweapon_r.GetComponent<Weapon>().another = playerweapon_l.GetComponent<Weapon>();
            }

            rightWeapon = playerrweapon_r.GetComponent<Weapon>();
        }

        if (robotParameter.lweapon_prefab != null)
        {
            GameObject playerlweapon_l = GameObject.Instantiate(robotParameter.lweapon_prefab);

            playerlweapon_l.transform.parent = LHand.transform;
            playerlweapon_l.transform.localPosition = new Vector3(0.0004f, 0.0072f, 0.004f);
            playerlweapon_l.transform.localEulerAngles = new Vector3(-90, 0, 180);
            playerlweapon_l.transform.localScale = new Vector3(1, 1, 1);

            if (playerlweapon_l.GetComponent<InfightWeapon>().dualwielded)
            {
                GameObject playerlweapon_r = GameObject.Instantiate(robotParameter.lweapon_prefab);

                playerlweapon_r.transform.parent = RHand.transform;
                playerlweapon_r.transform.localPosition = new Vector3(-0.0004f, 0.0072f, 0.004f);
                playerlweapon_r.transform.localEulerAngles = new Vector3(-90, 0, 180);
                playerlweapon_r.transform.localScale = new Vector3(1, 1, 1);

                playerlweapon_l.GetComponent<InfightWeapon>().this_is_slave = false;
                playerlweapon_l.GetComponent<InfightWeapon>().another = playerlweapon_r.GetComponent<InfightWeapon>();

                playerlweapon_r.GetComponent<InfightWeapon>().this_is_slave = true;
                playerlweapon_r.GetComponent<InfightWeapon>().another = playerlweapon_l.GetComponent<InfightWeapon>();
            }
    
            Sword = playerlweapon_l.GetComponent<InfightWeapon>();
        }

        if (robotParameter.subweapon_prefab != null)
        {
            GameObject playersubweapon_l = GameObject.Instantiate(robotParameter.subweapon_prefab);

            playersubweapon_l.transform.parent = chestWeapon_anchor[0].transform;
            playersubweapon_l.transform.localPosition = Vector3.zero;
            playersubweapon_l.transform.localEulerAngles = Vector3.zero;
            playersubweapon_l.transform.localScale = Vector3.one;

            if (playersubweapon_l.GetComponent<Weapon>().chest_paired)
            {
                GameObject playersubweapon_r = GameObject.Instantiate(robotParameter.subweapon_prefab);

                playersubweapon_r.transform.parent = chestWeapon_anchor[1].transform;
                playersubweapon_r.transform.localPosition = Vector3.zero;
                playersubweapon_r.transform.localEulerAngles = Vector3.zero;
                playersubweapon_r.transform.localScale = Vector3.one;

                playersubweapon_r.GetComponent<Weapon>().this_is_slave = true;

                playersubweapon_l.GetComponent<Weapon>().this_is_slave = false;
                playersubweapon_l.GetComponent<Weapon>().another = playersubweapon_r.GetComponent<Weapon>();

                
            }
  
            shoulderWeapon = playersubweapon_l.GetComponent<Weapon>();

        }
    }

    void StartSeeking(float multiplier = 1.0f)
    {
        if (lockonState != LockonState.LOCKON && Target_Robot != null)
        {
            lockonState = LockonState.SEEKING;
#if ACCURATE_SEEK        
            initial_lockon_angle = Quaternion.Angle(cameraRotation, GetTargetQuaternionForView(Target_Robot));
            seek_time = (int)(seek_time_max / multiplier);
#endif        
        }
    }

    void StartMirage(int baseduration)
    {
        if (robotParameter.itemFlag.HasFlag(ItemFlag.CounterMeasure))
            mirage_time = baseduration * 2;
        else
            mirage_time = baseduration;

        //if (team.affected_by_sensorarray > 0)
        //    mirage_time /= 2;

        enqueueAfterimage.enabled = true;
        afterimageRenderer.Clear();
        prev_virtual_targeted_position = virtual_targeted_position = GetCenter();
    }

    void StopMirage()
    {
        mirage_time = 0;
        enqueueAfterimage.enabled = false;
        afterimageRenderer.Clear();
    }

    public bool IsWingMan()
    {
        bool wingMan = false;

        if (groupInst == null)
            wingMan = true;
        else if (groupInst == team.armyInstance.groups[0])
            wingMan = true;

        return wingMan;
    }
}
