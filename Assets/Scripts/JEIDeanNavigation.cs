using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

internal sealed class JEIDeanNavigation
{
    readonly JEIDeanSettings cfg;
    readonly JEIDeanActor actor;
    readonly JEIDeanSenses senses;
    readonly NavMeshAgent agent;
    readonly NavMeshPath path = new();
    readonly List<NavMeshObstacle> doors = new();
    NavMeshDataInstance data;
    JEIDeanSettings.Route route;
    Transform floor;
    int waypoint;
    float repath;

    public JEIDeanNavigation(JEIDeanActor actor, JEIDeanSettings settings, JEIDeanSenses senses)
    {
        this.actor = actor;
        this.senses = senses;
        cfg = settings;
        agent = actor.Root.gameObject.AddComponent<NavMeshAgent>();
        agent.enabled = false;
        agent.radius = cfg.radius;
        agent.height = 1.72f;
        agent.acceleration = 24;
        agent.angularSpeed = cfg.turnRate;
        agent.stoppingDistance = cfg.arrival;
        agent.autoTraverseOffMeshLink = false;
        agent.updateRotation = false;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
    }

    public void Open(Transform level, JEIDeanSettings.Route config)
    {
        floor = level;
        route = config;
        data = NavMesh.AddNavMeshData(config.surface);
        // The baked mesh omits moving leaves. Carve their actual closed, sliding and swung positions.
        foreach(var door in floor.GetComponentsInChildren<JEIRoomDoor>())
        foreach(var box in door.GetComponentsInChildren<BoxCollider>())
        {
            if (!box.enabled || box.isTrigger || box.bounds.size.y < .4f || box.GetComponent<NavMeshObstacle>()) continue;
            var obstacle = box.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = box.size;
            obstacle.center = box.center;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = false;
            obstacle.carvingMoveThreshold = .06f;
            doors.Add(obstacle);
        }
    }
    public void Disable() { if (agent) agent.enabled = false; }
    public void Close()
    {
        Disable();
        if(data.valid) data.Remove();
        foreach (var door in doors) if(door) { door.enabled=false; Object.Destroy(door); }
        doors.Clear();
    }
    public Vector3 World(Vector2 p) => floor.TransformPoint(p.x,0,p.y);
    bool Sample(Vector3 goal, float range, out Vector3 result)
    {
        goal.y = floor.position.y;
        bool ok = NavMesh.SamplePosition(goal,out var hit,range,NavMesh.AllAreas);
        result = hit.position;
        return ok && Mathf.Abs(result.y-floor.position.y)<.18f;
    }
    public bool Spawn(Vector3 visitor, bool special)
    {
        float best = float.NegativeInfinity;
        Vector3 spawn = default;
        // Prefer an unseen point on the main circulation loop. A closed classroom need not
        // have a path to its occupant, but the patrol must still connect to the lift lobby.
        if (!Sample(World(new Vector2(JEILiftController.ShaftX,4.6f)),.8f,out Vector3 lobby)) return false;
        for(int i=0;i<route.points.Length;i++)
        {
            if(!Sample(World(route.points[i]),.6f,out Vector3 p)) continue;
            float distance = Vector3.Distance(p,visitor);
            if (distance < (special ? cfg.spawnRange.x : 10) || (!special && senses.InView(p))) continue;
            if(!NavMesh.CalculatePath(p,lobby,NavMesh.AllAreas,path) || path.status != NavMeshPathStatus.PathComplete) continue;
            float rank = special ? -Mathf.Abs(distance - (cfg.spawnRange.x+cfg.spawnRange.y)*.5f)
                - (distance > cfg.spawnRange.y ? 80 : 0) - (senses.InView(p) ? 20 : 0) : distance;
            if (rank <= best) continue;
            best=rank; spawn=p; waypoint=i;
        }
        if (float.IsNegativeInfinity(best)) return false;
        actor.Position(spawn,Vector3.ProjectOnPlane(World(route.points[(waypoint+1)%route.points.Length])-spawn, Vector3.up).normalized);
        agent.enabled = true;
        repath = 0;
        if (agent.isOnNavMesh) return true;
        agent.enabled=false; actor.Enable(false);
        return false;
    }
    public bool Active => agent && agent.enabled && agent.isOnNavMesh;
    public bool Arrived => Active && !agent.pathPending && (!agent.hasPath || agent.remainingDistance < cfg.arrival+.15f);
    public void Freeze(bool value) { if(Active) agent.isStopped = value; }
    public void Halt() { if (Active) agent.ResetPath(); repath=0; }
    public void Face(Vector3 target, float dt)
    {
        Vector3 v = Vector3.ProjectOnPlane(target-actor.Root.position,Vector3.up);
        if (v.sqrMagnitude > .001f)
            actor.Root.rotation = Quaternion.RotateTowards(actor.Root.rotation,Quaternion.LookRotation(v),cfg.turnRate*dt);
    }
    public void Travel(Vector3 target, float speed, float dt)
    {
        agent.speed = speed;
        repath -= dt;
        if (repath <= 0 && !agent.pathPending)
        {
            repath = .17f;
            if (Sample(target,1.6f,out var p)) agent.SetDestination(p);
        }
        if (agent.desiredVelocity.sqrMagnitude > .01f) Face(actor.Root.position+agent.desiredVelocity,dt);
    }
    public void Sweep(float speed, float dt)
    {
        if (Arrived && repath<=.04f)
        {
            waypoint=(waypoint+1)%route.points.Length;
            repath=0;
        }
        Travel(World(route.points[waypoint]),speed,dt);
    }
}
