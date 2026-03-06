using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class T2DPhysicsCore
{
    public static bool LineIntersection(Vector2 p1, Vector2 p2, Vector2 p3, Vector2 p4, ref Vector2 intersection)
    {
        float Ax, Bx, Cx, Ay, By, Cy, d, e, f, num/*,offset*/;
        float x1lo, x1hi, y1lo, y1hi;
        Ax = p2.x - p1.x;

        Bx = p3.x - p4.x;
        if (Ax < 0)
        {
            x1lo = p2.x; x1hi = p1.x;
        }
        else
        {
            x1hi = p2.x; x1lo = p1.x;
        }


        if (Bx > 0)
        {
            if (x1hi < p4.x || p3.x < x1lo) return false;
        }
        else
        {
            if (x1hi < p3.x || p4.x < x1lo) return false;
        }

        Ay = p2.y - p1.y;

        By = p3.y - p4.y;

        if (Ay < 0)
        {
            y1lo = p2.y; y1hi = p1.y;
        }
        else
        {
            y1hi = p2.y; y1lo = p1.y;
        }

        if (By > 0)
        {
            if (y1hi < p4.y || p3.y < y1lo) return false;
        }
        else
        {
            if (y1hi < p3.y || p4.y < y1lo) return false;
        }
        Cx = p1.x - p3.x;

        Cy = p1.y - p3.y;

        d = By * Cx - Bx * Cy;  // alpha numerator//

        f = Ay * Bx - Ax * By;  // both denominator//
        if (f > 0)
        {
            if (d < 0 || d > f) return false;
        }
        else
        {
            if (d > 0 || d < f) return false;
        }

        e = Ax * Cy - Ay * Cx;  // beta numerator//

        if (f > 0)
        {
            if (e < 0 || e > f) return false;
        }
        else
        {
            if (e > 0 || e < f) return false;
        }
        if (f == 0) return false;

        num = d * Ax; // numerator //

        intersection.x = p1.x + num / f;

        num = d * Ay;
        intersection.y = p1.y + num / f;

        return true;

    }
    public static Vector2[] CalculateMovementVector(Vector2 p1, Vector2 p2, Vector2 center, float radius)
    {
        //  get the distance between X and Z on the segment
        Vector2 dp = p2 - p1;

        float a = Vector2.Dot(dp, dp);
        float b = 2 * Vector2.Dot(dp, p1 - center);
        float c = Vector2.Dot(center, center) - 2 * Vector2.Dot(center, p1) + Vector2.Dot(p1, p1) - radius * radius;
        float bb4ac = b * b - 4 * a * c;
        if (Mathf.Abs(a) < float.Epsilon || bb4ac < 0)
        {
            //  line does not intersect
            return new Vector2[] { p2, p2 };
        }
        float mu1 = (-b + Mathf.Sqrt(bb4ac)) / (2 * a);
        float mu2 = (-b - Mathf.Sqrt(bb4ac)) / (2 * a);
        Vector2[] sect = new Vector2[2];
        sect[0] = p1 + mu1 * (p2 - p1);
        sect[1] = p1 + mu2 * (p2 - p1);

        return sect;
    }

    public static Vector2[] FindCircleContactPoints(Vector2 circleACenter, float circleARadius, Vector2 circleBCenter, float circleBRadius)
    {
        // Calculate the vector between the centers of the two circles
        Vector2 centerDifference = circleBCenter - circleACenter;

        // Calculate the distance between the centers of the two circles
        float centerDistance = centerDifference.magnitude;

        // Check if the circles are intersecting or if one circle is contained within the other
        if (centerDistance <= Mathf.Abs(circleARadius - circleBRadius) || centerDistance >= circleARadius + circleBRadius)
        {
            // No contact points found, return an empty array
            return new Vector2[0];
        }

        // Calculate the direction vector from circle A to circle B
        Vector2 direction = centerDifference.normalized;

        // Calculate the contact points
        Vector2 contactPointA = circleACenter + direction * (circleARadius / (circleARadius + circleBRadius)) * centerDistance;
        Vector2 contactPointB = circleBCenter - direction * (circleBRadius / (circleARadius + circleBRadius)) * centerDistance;

        // Return the contact points
        return new Vector2[] { contactPointA, contactPointB };
    }

    public class T2DPhysicsShape
    {
        public List<Vector2> points;
        public Vector2 pivot;
    }
}