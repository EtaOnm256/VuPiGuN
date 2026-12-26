using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static WorldManager;

public class SolidRifle : Weapon
{
    [SerializeField]GameObject bullet_prefab;
    [SerializeField] GameObject solidemit_prefab;
    [SerializeField] GameObject barrel_origin;

    private const int Max_Ammo = 6;

    public override int MaxEnergy
    {
        get
        {
            return Max_Ammo * Reload_Time;
        }
    }

    private const int Reload_Time = 60;

    int _energy = 0;

    [SerializeField] int bundle = 1;
    [SerializeField] float disperse = 0.0f;
    [SerializeField] float disperse_min = 0.0f;
    public GameObject firePoint;
    //public override bool dualwielded
    //{
    //    get { return true; }
    //}

    [SerializeField] float _firing_multiplier = 1.15f;

    override public float firing_multiplier
    {
        get { return _firing_multiplier; }
    }
    override public float lockon_multiplier
    {
        get { return 1.15f; }
    }

    [SerializeField] float _aiming_angle_speed = 1.5f;
    override public float aiming_angle_speed
    {
        get { return _aiming_angle_speed; }
    }

    [SerializeField] bool _twohanded = false;
    override public bool twohanded
    {
        get { return _twohanded; }
    }

    [SerializeField] float _limit_range_max = float.MaxValue;

    override public float limit_range_max => _limit_range_max;

    public override int energy
    {
        set
        {
            if (_energy != value)
            {
                _energy = value;

                weaponPanelItem.ammoText.text = (_energy/ Reload_Time).ToString();
                weaponPanelItem.ammoSlider.value = _energy;

                if((_energy / Reload_Time) <= 0)
                {
                    weaponPanelItem.ammoText.color = Color.red;
                    weaponPanelItem.iconImage.color = Color.red;
                }
                else
                {
                    weaponPanelItem.ammoText.color = Color.white;
                    weaponPanelItem.iconImage.color = Color.white;
                }
            }
        }

        get
        {
            return _energy;
        }
    }

    protected override void OnAwake()
    {
        weaponPanelItem.iconImage.sprite = Resources.Load<Sprite>("UI/BeamRifle");
    }

    // Start is called before the first frame update
    protected override void OnStart()
    {
        weaponPanelItem.ammoSlider.maxValue = MaxEnergy;
        energy = MaxEnergy;

        Projectile bullet = bullet_prefab.GetComponent<Projectile>();
        projectile_speed = bullet.speed;
    }

    // Update is called once per frame
    protected override void OnFixedUpdate()
    {
        energy = Mathf.Min(MaxEnergy, energy + 1);

        if ((shotModifier == ShotModifier.BURST3 || energy >= Reload_Time) && trigger)
        {
            for (int i = 0; i < bundle; i++)
            {
                GameObject bullet_obj = GameObject.Instantiate(bullet_prefab, firePoint.transform.position, firePoint.transform.rotation);

                Projectile bullet = bullet_obj.GetComponent<Projectile>();

                Quaternion rotate = Quaternion.AngleAxis(((float)i) / bundle * 360.0f, Vector3.forward);

                Vector3 dir_rel = rotate * Quaternion.Euler((Random.value) * disperse + disperse_min, 0.0f, 0.0f) * Vector3.forward;

                Quaternion dir_origin;

                dir_origin = transform.rotation;

                bullet.direction = dir_origin * dir_rel;
                bullet.target = Target_Robot;
                bullet.team = owner.team;
                //bullet.worldManager = owner.worldManager;
                bullet.owner = owner;
                bullet.itemFlag = owner.robotParameter.itemFlag;
                bullet.shotModifier = shotModifier;
                bullet.barrel_origin = barrel_origin.transform.position;
               
            }

            GameObject solidemit_obj = GameObject.Instantiate(solidemit_prefab, firePoint.transform.position, firePoint.transform.rotation);
            solidemit_obj.transform.localScale = Vector3.one;

            if(shotModifier!=ShotModifier.BURST3)
                energy -= Reload_Time;
        }
    }

 }
