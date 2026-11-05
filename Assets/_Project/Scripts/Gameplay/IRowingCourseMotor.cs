using UnityEngine;

namespace Noddsay.Gameplay
{
    /// <summary>Course-specific movement behind the shared race/input/HUD contract.</summary>
    public interface IRowingCourseMotor
    {
        float Progress { get; }
        float Distance { get; }
        float Speed { get; }
        bool Finished { get; }
        bool CanRow { get; }
        Vector3 CourseForward { get; }
        Vector3 Velocity { get; }
        float SurfaceHeight { get; }
        bool Stroke(bool left, bool backward);
        void Step(float boostSpeed, bool stopped);
        void Restart();
        void Recover(float setback);
        Vector3 CameraPosition(float distance, float height);
    }
}
