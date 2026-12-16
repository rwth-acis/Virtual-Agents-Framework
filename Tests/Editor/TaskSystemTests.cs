using i5.VirtualAgents.AgentTasks;
using i5.VirtualAgents.ScheduleBasedExecution;
using NUnit.Framework;

namespace i5.VirtualAgents.Editor.Tests
{
    /// <summary>
    /// EditMode tests for the task system (abort handling, task bundles) which don't need an agent
    /// </summary>
    public class TaskSystemTests
    {
        // A task without any behaviour whose state is controlled by the test
        private class FakeTask : AgentBaseTask
        {
            public TaskState Result = TaskState.Running;

            public override TaskState EvaluateTaskState()
            {
                return Result;
            }
        }

        // ticks the task several times so that the bundle's task manager can advance through its subtasks
        private static void TickRepeatedly(AgentBaseTask task, int times = 10)
        {
            for (int i = 0; i < times; i++)
            {
                task.Tick(null);
            }
        }

        [Test]
        public void AnimationTask_AbortWhileWaiting_SetsAbortedAndRaisesEvent()
        {
            AgentAnimationTask task = new AgentAnimationTask("Wave", 1f);
            int abortedEvents = 0;
            task.OnTaskAborted += () => abortedEvents++;

            task.Abort();

            Assert.AreEqual(TaskState.Aborted, task.State);
            Assert.AreEqual(1, abortedEvents);
        }

        [Test]
        public void FinishTask_AfterAbort_StaysAborted()
        {
            FakeTask task = new FakeTask();
            int finishedEvents = 0;
            task.OnTaskFinished += () => finishedEvents++;
            task.Tick(null);
            task.Abort();

            task.FinishTask();
            task.FinishTaskAsFailed();

            Assert.AreEqual(TaskState.Aborted, task.State);
            Assert.AreEqual(0, finishedEvents);
        }

        [Test]
        public void Bundle_AbortWithQueuedAnimationTask_EndsAborted()
        {
            FakeTask running = new FakeTask();
            AgentAnimationTask queuedAnimation = new AgentAnimationTask("Wave", 1f);
            TaskBundle bundle = new TaskBundle();
            bundle.AddTask(running);
            bundle.AddTask(queuedAnimation);
            int abortedEvents = 0;
            bundle.OnTaskAborted += () => abortedEvents++;
            TickRepeatedly(bundle);

            bundle.Abort();

            Assert.AreEqual(TaskState.Aborted, bundle.State);
            Assert.AreEqual(1, abortedEvents);
            Assert.AreEqual(TaskState.Aborted, running.State);
            Assert.AreEqual(TaskState.Aborted, queuedAnimation.State);
        }

        [Test]
        public void Bundle_LastSubtaskAbortedByFailedDependency_Fails()
        {
            FakeTask first = new FakeTask { Result = TaskState.Failure };
            FakeTask last = new FakeTask();
            last.WaitFor(first);
            TaskBundle bundle = new TaskBundle();
            bundle.AddTask(first);
            bundle.AddTask(last);
            int finishedEvents = 0;
            bundle.OnTaskFinished += () => finishedEvents++;

            TickRepeatedly(bundle);

            Assert.AreEqual(TaskState.Failure, bundle.State);
            Assert.AreEqual(1, finishedEvents);
            Assert.AreEqual(TaskState.Aborted, last.State);
        }

        [Test]
        public void Bundle_MiddleSubtaskFails_FailsAndAbortsRest()
        {
            FakeTask first = new FakeTask { Result = TaskState.Failure };
            FakeTask second = new FakeTask();
            FakeTask third = new FakeTask();
            TaskBundle bundle = new TaskBundle();
            bundle.AddTask(first);
            bundle.AddTask(second);
            bundle.AddTask(third);
            int finishedEvents = 0;
            bundle.OnTaskFinished += () => finishedEvents++;

            TickRepeatedly(bundle);

            Assert.AreEqual(TaskState.Failure, bundle.State);
            Assert.AreEqual(1, finishedEvents);
            Assert.AreEqual(TaskState.Aborted, second.State);
            Assert.AreEqual(TaskState.Aborted, third.State);
        }

        [Test]
        public void Bundle_AllSubtasksSucceed_Succeeds()
        {
            FakeTask first = new FakeTask { Result = TaskState.Success };
            FakeTask second = new FakeTask { Result = TaskState.Success };
            TaskBundle bundle = new TaskBundle();
            bundle.AddTask(first);
            bundle.AddTask(second);

            TickRepeatedly(bundle);

            Assert.AreEqual(TaskState.Success, bundle.State);
            Assert.AreEqual(TaskState.Success, first.State);
            Assert.AreEqual(TaskState.Success, second.State);
        }

        [Test]
        public void TaskManager_FailedTask_SetsFlag_ClearResets()
        {
            AgentTaskManager manager = new AgentTaskManager();
            manager.ScheduleTask(new FakeTask { Result = TaskState.Failure });
            Assert.IsFalse(manager.HasFailedOrAbortedTask);

            // first update takes the task from the queue, second one runs it
            manager.Update();
            manager.Update();

            Assert.IsTrue(manager.HasFailedOrAbortedTask);
            Assert.AreEqual(TaskState.Failure, manager.CheckTaskQueueStates());

            manager.Clear(true);

            Assert.IsFalse(manager.HasFailedOrAbortedTask);
        }
    }
}
