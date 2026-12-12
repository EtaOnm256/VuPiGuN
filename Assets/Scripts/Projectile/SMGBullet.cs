using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
public class SMGBullet : Projectile
{
    public LineRenderer lineRenderer;

    public Quaternion initial_direction;

    public float MaxLength = 3.0f;

    Vector3 start_pos;

    const int positionCount = 4;

    [SerializeField] int damage = 10;
    // Start is called before the first frame update
    protected override void OnStart()
    {
        //lineRenderer.positionCount = positionCount;

        position = start_pos = transform.position;

        for (int i = 0; i < positionCount; i++)
        {
            lineRenderer.SetPosition(i, start_pos);
        }

        initial_direction = Quaternion.LookRotation(direction);

        switch (shotModifier)
        {
            case Weapon.ShotModifier.CHARGED:
                speed *= 1.3f;
                damage = (int)(damage * 2.0f);
                break;
            case Weapon.ShotModifier.BURST3:
                homing_strength *= 2.0f;
                homing_limit *= 2.0f;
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

    [SerializeField] float homing_strength = 0.3f;
    [SerializeField] float homing_limit = 3.0f;

    [SerializeField] int time = 120;

    [SerializeField] RobotController.KnockBackType_Deal knockBackType = RobotController.KnockBackType_Deal.None;

    [SerializeField] float deaccelerate = 0.0f;

    // Update is called once per frame
    protected override void OnFixedUpdate()
    {

        
        if (!dead)
        {
            position = lineRenderer.GetPosition(positionCount - 1) + direction * speed;

            lineRenderer.SetPosition(positionCount - 1, lineRenderer.GetPosition(positionCount - 1) + direction * speed);

            float length = (lineRenderer.GetPosition(positionCount - 1) - start_pos).magnitude;

            length = Mathf.Min(length, MaxLength);

            Vector3 view_dir = (lineRenderer.GetPosition(positionCount - 1) - start_pos).normalized;

            lineRenderer.SetPosition(0, lineRenderer.GetPosition(positionCount - 1) - view_dir * length);



            if (target != null)
            {
                Quaternion qDirection = Quaternion.LookRotation(direction, Vector3.up);

                Quaternion qTarget = Quaternion.LookRotation(target.GetCurrentTargetedPosition() - lineRenderer.GetPosition(1));

                if (Quaternion.Angle(qDirection, qTarget) < 90.0f)
                {
                    Quaternion qDirection_new = Quaternion.RotateTowards(qDirection, qTarget, homing_strength);

                    Quaternion qDirection_result = Quaternion.RotateTowards(initial_direction, qDirection_new, homing_limit);

                    direction = qDirection_result * Vector3.forward;
                }
            }

            Vector3 origin, goal;

            if (first && barrel_origin.x != Mathf.NegativeInfinity)
                origin = barrel_origin;
            else
                origin = lineRenderer.GetPosition(positionCount - 1);

            goal = lineRenderer.GetPosition(positionCount - 1) + direction.normalized * speed;
       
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
                    if (robotController != null && robotController != owner)
                    {
                        if (!robotController.has_hitbox)
                            continue;

                        if (hitHistoryRC.Contains(robotController))
                            continue;

                        hitHistoryRC[hitHistoryRCCount++] = robotController;

                        if (knockBackType == RobotController.KnockBackType_Deal.None)
                            robotController.DoHitStop(5);

                        if (owner == null || robotController.team != owner.team)
                            robotController.TakeDamage(rayCastHit[i].point, direction, damage, knockBackType, owner);

                        dead = true;
                    }
                    else
                    {
                        dead = true;
                    }
                    if (rayCastHit[i].collider.gameObject.layer != 3)
                    {
                        GameObject hitEffect = GameObject.Instantiate(hitEffect_prefab, rayCastHit[i].point, Quaternion.LookRotation(view_dir, Vector3.up));

                        hitEffect.transform.localScale = Vector3.one * 0.5f;
                    }
                }
            }



         


            if (time-- <= 0)
            {
                dead = true;
            }
        }
        else
        {
            Vector3 view_dir = (lineRenderer.GetPosition(positionCount - 1) - start_pos).normalized;

            if (speed <= 0.0f || (lineRenderer.GetPosition(positionCount - 1) - lineRenderer.GetPosition(0)).magnitude <= speed)
            {
                GameObject.Destroy(gameObject);
            }
            else
            {
                lineRenderer.SetPosition(0, lineRenderer.GetPosition(0) + view_dir * speed);
            }

            
        }

        for(int i=1;i< positionCount - 1;i++)
        {
            lineRenderer.SetPosition(i, lineRenderer.GetPosition(0)+ (lineRenderer.GetPosition(positionCount - 1)- lineRenderer.GetPosition(0))*i/(positionCount-i));
        }

        speed -= deaccelerate;

        first = false;
    }
}
