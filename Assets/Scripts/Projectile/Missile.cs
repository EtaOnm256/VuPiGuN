using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
public class Missile : Projectile
{
    public Quaternion initial_direction;

    Vector3 start_pos;

    

    // Start is called before the first frame update
    protected override void OnStart()
    {
     

        position = start_pos = transform.position;

        initial_direction = Quaternion.LookRotation(direction);

        switch(shotModifier)
        {
            case Weapon.ShotModifier.CHARGED:
                speed *= 1.3f;
                damage = (int)(damage * 2.0f);
                break;
            case Weapon.ShotModifier.BURST3:
                damage = (int)(damage * 0.5f);
                homing_strength *= 0.5f;
                homing_limit *= 0.5f;
                break;
            case Weapon.ShotModifier.BURST2:
                damage = (int)(damage * 0.75f);
                homing_strength *= 0.5f;
                homing_limit *= 0.5f;
                break;
        }

        //if (itemFlag.HasFlag(RobotController.ItemFlag.TrackingSystem))
        //{
        //    homing_limit *= 1.5f;
        //    homing_strength *= 1.5f;
        //}
    }

    RaycastHit[] rayCastHit = new RaycastHit[8];

    public GameObject hitEffect_prefab;

    GameObject[] hitHistory = new GameObject[8];
    RobotController[] hitHistoryRC = new RobotController[8];

    int hitHistoryCount = 0;
    int hitHistoryRCCount = 0;

	int time = 180;

    [SerializeField] float homing_strength = 0.75f;
    [SerializeField] float homing_limit = 45.0f;
    [SerializeField] bool predict = false;

    public MeshRenderer meshRenderer;
    public Effekseer.EffekseerEmitter boostEmitter;

    [SerializeField] TrailRenderer trailRenderer;

    [SerializeField]int damage = 100;
    [SerializeField] bool cluster = false;
    [SerializeField] GameObject cluster_prefab = null;

        // Update is called once per frame
    protected override void OnFixedUpdate()
    {
        if (!dead)
        {
            if (target != null)
            {
                Quaternion qDirection = Quaternion.LookRotation(direction, Vector3.up);

                Vector3 targetPosition;

                if (predict)
                    targetPosition = target.GetPredictedTargetedPosition(position, speed);
                else
                    targetPosition = target.GetCurrentTargetedPosition();

                Quaternion qTarget = Quaternion.LookRotation(targetPosition - transform.position);

                float angle = Quaternion.Angle(qDirection, qTarget);

                if (angle < 90.0f)
                {
                    Quaternion qDirection_new = Quaternion.RotateTowards(qDirection, qTarget, homing_strength);

                    Quaternion qDirection_result = Quaternion.RotateTowards(initial_direction, qDirection_new, homing_limit);

                    direction = qDirection_result * Vector3.forward;

                    if(cluster)
                    {
                        float dot = Vector3.Dot(targetPosition - transform.position, direction.normalized);

                        if(dot < 25.0f)
                        {
                            for (int i = 0; i < 32; i++)
                            {
                                GameObject beam_obj = GameObject.Instantiate(cluster_prefab, position, transform.rotation);

                                SMGBullet beam = beam_obj.GetComponent<SMGBullet>();

                                Quaternion rotate = Quaternion.AngleAxis(((float)i) / 32 * 360.0f, Vector3.forward);

                                Vector3 dir_rel = rotate * Quaternion.Euler((Random.value) * 15.0f + 0.0f, 0.0f, 0.0f) * Vector3.forward;

                                Quaternion dir_origin;

                                dir_origin = transform.rotation;

                                beam.direction = dir_origin * dir_rel;
                                //beam.target = Target_Robot;
                                beam.target = null;
                                beam.team = owner.team;
                                beam.owner = owner;
                                beam.shotModifier = shotModifier;
                            }
                            dead = true;
                        }
                    }
                }
            }

            if (!dead)
            {
                Vector3 origin,goal;

                if (first && barrel_origin.x != Mathf.NegativeInfinity)
                    origin = barrel_origin;
                else
                    origin = transform.position;

                goal = transform.position + direction.normalized * speed;

                Ray ray = new Ray(origin, goal-origin);

                int numhit = Physics.RaycastNonAlloc(ray, rayCastHit, (goal-origin).magnitude, 1 << 6 | WorldManager.layerPattern_Building);

                for (int i = 0; i < numhit; i++)
                {
                    if (hitHistory.Contains(rayCastHit[i].collider.gameObject))
                        continue;

                    hitHistory[hitHistoryCount++] = rayCastHit[i].collider.gameObject;



                    RobotController robotController = rayCastHit[i].collider.gameObject.GetComponentInParent<RobotController>();
                    if (robotController != owner || owner == null)
                    {
                        if (robotController != null && robotController != owner)
                        {
                            if (!robotController.has_hitbox)
                                continue;

                            if (hitHistoryRC.Contains(robotController))
                                continue;

                            hitHistoryRC[hitHistoryRCCount++] = robotController;

                            if (owner == null || robotController.team != owner.team)
                                robotController.TakeDamage(rayCastHit[i].point, direction, damage, RobotController.KnockBackType_Deal.Normal, owner);


                        }

                        GameObject explode = GameObject.Instantiate(hitEffect_prefab, rayCastHit[i].point, Quaternion.identity);

                        if(boostEmitter != null)
                            boostEmitter.SendTrigger(0);
                        dead = true;
                    }
                }



                position = transform.position += direction * speed;
                transform.rotation = Quaternion.LookRotation(direction);

                if (time-- <= 0)
                {
                    dead = true;
                    if (boostEmitter != null)
                        boostEmitter.SendTrigger(0);
                }
            }
        }
        else
        {
            meshRenderer.enabled = false;
            if (boostEmitter != null)
            {
                boostEmitter.SendTrigger(0);

                if (boostEmitter.instanceCount <= 0)
                    GameObject.Destroy(gameObject);
            }

            if (trailRenderer != null)
            {
                if (trailRenderer.positionCount == 0)
                    GameObject.Destroy(gameObject);
            }
        }

        first = false;
    }

    private void Awake()
    {
        WorldManager.current_instance.pausables.Add(this);

    }

    public override void OnPause()
    {
        if (boostEmitter != null)
            boostEmitter.paused = true;
    }

    public override void OnUnpause()
    {
        if (boostEmitter != null)
            boostEmitter.paused = false;
    }

    private void OnDestroy()
    {
        WorldManager.current_instance.pausables.Remove(this);
    }
}
