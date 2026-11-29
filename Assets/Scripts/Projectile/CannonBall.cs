using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using System.IO;
public class CannonBall : Projectile
{
    public Quaternion initial_direction;

    Vector3 start_pos;

    //static public float Speed = 2.0f;

    // Start is called before the first frame update
    protected override void OnStart()
    {
     

        position = start_pos = transform.position;

        initial_direction = Quaternion.LookRotation(direction);

        //speed = Speed;

        switch (shotModifier)
        {
            case Weapon.ShotModifier.CHARGED:
                speed *= 1.3f;
                damage = (int)(damage * 2.0f);
                break;
            case Weapon.ShotModifier.BURST2:
                damage = (int)(damage * 0.75f);
                //homing_strength *= 0.5f;
                //homing_limit *= 0.5f;
                break;
        }
    }

    RaycastHit[] rayCastHit = new RaycastHit[8];

    public GameObject hitEffect_prefab;

    GameObject[] hitHistory = new GameObject[8];
    RobotController[] hitHistoryRC = new RobotController[32];

    int hitHistoryCount = 0;
    int hitHistoryRCCount = 0;

	int time = 180;

    public float gravity = -0.5f;

    public MeshRenderer meshRenderer;

    [SerializeField] bool explode = false;
    [SerializeField] float explode_radius = 25.0f;

    [SerializeField] int damage = 125;

    [SerializeField] float homing_strength = 0.5f;

    // Update is called once per frame
    protected override void OnFixedUpdate()
    {
        float Gravity_thisFrame = gravity;
        {
            if (target != null)
            {
                Vector3 relative = (target.GetCurrentTargetedPosition() - position);
                
                float h = relative.y;

                relative.y = 0.0f;

                float l = relative.magnitude;
                Vector3 velocity_h = direction * speed / Time.deltaTime;
                float v = velocity_h.y;

                velocity_h.y = 0.0f;
                
                float t = l / velocity_h.magnitude;

                float g = gravity / Time.deltaTime;

                float hp = v*t+g * t * t / 2;

                /*  if (vertical_homing)
                  {
                      if (hp < h)
                      {
                          if (shotModifier == Weapon.ShotModifier.BURST2)
                              Gravity_thisFrame = gravity * 0.5f;
                          else
                              Gravity_thisFrame = 0.0f;
                      }
                      else
                      {
                          if (shotModifier == Weapon.ShotModifier.BURST2)
                              Gravity_thisFrame = gravity * 1.5f;
                          else
                              Gravity_thisFrame = gravity * 2;
                      }
                  }*/

                

                Quaternion qDirection = Quaternion.LookRotation(velocity_h, Vector3.up);

                Quaternion qTarget = Quaternion.LookRotation(relative);

                if (Quaternion.Angle(qDirection, qTarget) < 90.0f)
                {
                    float pitch_fix;
                    if (hp < h)
                    {
                        if (shotModifier == Weapon.ShotModifier.BURST2)
                            pitch_fix = -homing_strength / 2.0f;
                        else
                            pitch_fix = -homing_strength;
                    }
                    else
                    {
                        if (shotModifier == Weapon.ShotModifier.BURST2)
                            pitch_fix = homing_strength / 2.0f;
                        else
                            pitch_fix = homing_strength;
                    }

                    Quaternion qDirection_toward = Quaternion.RotateTowards(qDirection, qTarget, shotModifier == Weapon.ShotModifier.BURST2 ? homing_strength / 2.0f : homing_strength);
                    Quaternion qDirection_fix = qDirection_toward * Quaternion.AngleAxis(pitch_fix, Vector3.right)* Quaternion.Inverse(qDirection);

                    direction = qDirection_fix * direction;
                }


                /*Quaternion qDirection = Quaternion.LookRotation(direction, Vector3.up);

                Quaternion qTarget = Quaternion.LookRotation(target.GetCurrentTargetedPosition() - transform.position);

                if (Quaternion.Angle(qDirection, qTarget) < 90.0f)
                {
                    Quaternion qDirection_new = Quaternion.RotateTowards(qDirection, qTarget, homing_strength);

                    Quaternion qDirection_result = Quaternion.RotateTowards(initial_direction, qDirection_new, 360.0f);

                    direction = qDirection_result * Vector3.forward;
                }*/
            }

            Vector3 Velocity = direction * speed;

            Velocity.y += Gravity_thisFrame * Time.deltaTime;

            direction = Velocity.normalized;
            speed = Velocity.magnitude;

            Vector3 origin, goal;

            if (first && barrel_origin.x != Mathf.NegativeInfinity)
                origin = barrel_origin;
            else
                origin = transform.position;

            goal = transform.position + direction.normalized * speed;

            Ray ray = new Ray(origin, goal - origin);

            int numhit = Physics.RaycastNonAlloc(ray, rayCastHit, (goal - origin).magnitude, 1 << 6 | WorldManager.layerPattern_Building);

            for (int i = 0; i < numhit; i++)
            {
                if (hitHistory.Contains(rayCastHit[i].collider.gameObject))
                    continue;

                hitHistory[hitHistoryCount++] = rayCastHit[i].collider.gameObject;

                RobotController robotController = rayCastHit[i].collider.gameObject.GetComponentInParent<RobotController>();

                if (robotController != owner || owner == null)
                {
                     if (!explode && robotController != null)
                    {
                        if (!robotController.has_hitbox)
                            continue;

                        if (hitHistoryRC.Contains(robotController))
                            continue;

                        hitHistoryRC[hitHistoryRCCount++] = robotController;

                        if (owner == null || robotController.team != owner.team)
                            robotController.TakeDamage(rayCastHit[i].point, direction, damage, RobotController.KnockBackType_Deal.Normal, owner);


                    }
                    else if(explode)
                    {
                        Collider[] explodetHit = new Collider[32];

                        int explodenumhit = Physics.OverlapSphereNonAlloc(origin, explode_radius, explodetHit, 1 << 6);

                        hitHistoryRCCount = 0;
                        System.Array.Fill(hitHistoryRC, null);
                        for (int j = 0; j < explodenumhit; j++)
                        {
                            RobotController robotExplode = explodetHit[j].gameObject.GetComponentInParent<RobotController>();

                            if (robotExplode != null)
                            {
                                if (!robotExplode.has_hitbox)
                                    continue;

                                if (hitHistoryRC.Contains(robotExplode))
                                    continue;

                                hitHistoryRC[hitHistoryRCCount++] = robotExplode;

                                if (owner == null || robotExplode.team != owner.team)
                                    robotExplode.TakeDamage(position, robotExplode.GetCenter() - position, damage, RobotController.KnockBackType_Deal.Normal, owner);
                            }
                        }
                    }
                    GameObject explode_obj = GameObject.Instantiate(hitEffect_prefab, rayCastHit[i].point, transform.rotation);
                    GameObject.Destroy(gameObject);
                    return;
                }
            }

        

            transform.position = goal;
            position = transform.position;
            transform.rotation = Quaternion.LookRotation(direction,Vector3.up);
 
            if (time-- <= 0)
            {
                GameObject.Destroy(gameObject);
            }
        }

        first = false;
    }
}
