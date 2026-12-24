using RGFileImport;
using UnityEngine;

public partial class PlayerMain: MonoBehaviour
{
// standing jump
    public class State_jump_start: State
    {
        public State_jump_start(PlayerMain m):base(m)
        {
            id = (int)RGRGMAnimStore.AnimGroup.anim_jump_start;
        }
        public override void Entry()
        {
            main.animShouldExit = true;
            main.player.SetAnim((int)RGRGMAnimStore.AnimGroup.anim_jump_start, 0);
        }
    }
    public class State_jump_up: State
    {
        public State_jump_up(PlayerMain m):base(m)
        {
            id = (int)RGRGMAnimStore.AnimGroup.anim_jump_up;
        }
        public override void Entry()
        {
            main.animShouldExit = true;
            main.player.SetAnim((int)RGRGMAnimStore.AnimGroup.anim_jump_up, 0);
            main._velocity = Vector3.up* (1.0f * main.config.jumpHeight);
            main._isGrounded = false;
        }
    }
    public class State_fall: State
    {
        public State_fall(PlayerMain m):base(m)
        {
            id = (int)RGRGMAnimStore.AnimGroup.anim_fall;
        }
        public override void Entry()
        {
            main.player.SetAnim((int)RGRGMAnimStore.AnimGroup.anim_fall, 0);
        }
    }
    public class State_land: State
    {
        public State_land(PlayerMain m):base(m)
        {
            id = (int)RGRGMAnimStore.AnimGroup.anim_land;
        }
        public override void Entry()
        {
            main.animShouldExit = true;
            main.player.SetAnim((int)RGRGMAnimStore.AnimGroup.anim_land, 0);
            main._isGrounded = true;
        }
    }

// forward jump
    public class State_jump_start_forward: State_jump_start
    {
        public State_jump_start_forward(PlayerMain m):base(m)
        {
            id = (int)RGRGMAnimStore.AnimGroup.anim_jump_start+1000;
        }
    }

    public class State_jump_forward: State
    {
        public State_jump_forward(PlayerMain m):base(m)
        {
            id = (int)RGRGMAnimStore.AnimGroup.anim_jump_forward;
        }
        public override void Entry()
        {
            main.animShouldExit = true;
            // TODO: which animation here?
            main.player.SetAnim((int)RGRGMAnimStore.AnimGroup.anim_jump_forward, 0);

            main._velocity = Vector3.up* (main.config.jumpHeight);
            main._velocity += Vector3.forward* (main.config.walkForwardJumpSpeed);
            main._isGrounded = false;
        }
    }

// backward jump
    public class State_jump_start_backward: State_jump_start
    {
        public State_jump_start_backward(PlayerMain m):base(m)
        {
            id = (int)RGRGMAnimStore.AnimGroup.anim_jump_start+1001;
        }
    }
    public class State_jump_backward: State
    {
        public State_jump_backward(PlayerMain m):base(m)
        {
            id = (int)RGRGMAnimStore.AnimGroup.anim_jump_backward;
        }
        public override void Entry()
        {
            main.animShouldExit = true;
            main.player.SetAnim((int)RGRGMAnimStore.AnimGroup.anim_jump_backward, 0);
            main._velocity = Vector3.up* (main.config.jumpHeight);
            main._velocity += Vector3.forward* -(main.config.walkBackwardJumpSpeed);
            main._isGrounded = false;
        }
    }
    public class State_fall_backward: State
    {
        public State_fall_backward(PlayerMain m):base(m)
        {
            id = (int)RGRGMAnimStore.AnimGroup.anim_fall_backward;
        }
        public override void Entry()
        {
            main.player.SetAnim((int)RGRGMAnimStore.AnimGroup.anim_fall_backward, 0);
        }
    }
    public class State_land_backward: State
    {
        public State_land_backward(PlayerMain m):base(m)
        {
            id = (int)RGRGMAnimStore.AnimGroup.anim_land_backward;
        }
        public override void Entry()
        {
            main.animShouldExit = true;
            main.player.SetAnim((int)RGRGMAnimStore.AnimGroup.anim_land_backward, 0);
            main._isGrounded = true;
        }
    }


// run jump
// right foot
    public class State_jump_run_right_start: State
    {
        public State_jump_run_right_start(PlayerMain m):base(m)
        {
            id = (int)RGRGMAnimStore.AnimGroup.anim_jump_right_start;
        }
        public override void InternalEntry()
        {

            main.animShouldExit = true;
            main.player.SetAnim((int)RGRGMAnimStore.AnimGroup.anim_jump_start, 0);
        }
    }
    public class State_jump_run_right: State
    {
        public State_jump_run_right(PlayerMain m):base(m)
        {
            id = (int)RGRGMAnimStore.AnimGroup.anim_jump_right;
        }
        public override void Entry()
        {
            main.animShouldExit = true;
            main.player.SetAnim((int)RGRGMAnimStore.AnimGroup.anim_jump_right, 0);
            main._velocity = Vector3.up* (2.0f * main.config.jumpHeight);
            main._velocity += Vector3.forward* (main.config.runForwardJumpSpeed);
            main._isGrounded = false;
        }
    }
    public class State_jump_run_fall_right: State
    {
        public State_jump_run_fall_right(PlayerMain m):base(m)
        {
            id = (int)RGRGMAnimStore.AnimGroup.anim_fall_right;
        }
        public override void Entry()
        {
            main.player.SetAnim((int)RGRGMAnimStore.AnimGroup.anim_fall_right, 0);
        }
    }
    public class State_jump_run_land_right: State
    {
        public State_jump_run_land_right(PlayerMain m):base(m)
        {
            id = (int)RGRGMAnimStore.AnimGroup.anim_land_right;
        }
        public override void Entry()
        {
            main.animShouldExit = true;
            main.player.SetAnim((int)RGRGMAnimStore.AnimGroup.anim_land_right, 0);
            main._isGrounded = true;
        }
        public override void Exit()
        {
            // we need to zero the velocity here since jump_run is an internal state
            main._velocity = Vector3.zero;
        }
    }
}
