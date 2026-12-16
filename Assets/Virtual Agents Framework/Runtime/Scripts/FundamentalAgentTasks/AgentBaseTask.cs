using i5.Toolkit.Core.Utilities;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace i5.VirtualAgents.AgentTasks
{
    /// <summary>
    /// Base class which provides default implementations for the interface methods
    /// Using this class avoids repeatedly implementing empty interface classes if they are not needed
    /// </summary>
    public abstract class AgentBaseTask : BaseTask, IAgentTask
    {
        /// <summary>
        /// List of tasks which need to finish first in order for this task to start
        /// </summary>
        public List<IAgentTask> DependsOnTasks
        {
            get;
            protected set;
        }

        /// <summary>
        /// Event which is raised when this task has finished
        /// </summary>
        public event Action OnTaskFinished;

        /// <summary>
        /// Event which is raised when this task has been aborted
        /// </summary>
        public event Action OnTaskAborted;

        /// <summary>
        /// Indicates whether this task is ready to start execution
        /// Checks whether all depending tasks have succeeded
        /// Can be overridden to add custom conditions in child classes
        /// </summary>
        public virtual bool CanStart
        {
            get
            {
                foreach (IAgentTask task in DependsOnTasks)
                {
                    if (task.State != TaskState.Success)
                    {
                        return false;
                    }
                }
                return true;
            }
        }

        /// <summary>
        /// Indicates whether any prerequisite task has failed or been aborted
        /// </summary>
        public bool HasFailedOrAbortedDependency
        {
            get
            {
                foreach (IAgentTask task in DependsOnTasks)
                {
                    if (task.State == TaskState.Failure || task.State == TaskState.Aborted)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        /// <summary>
        /// Indicates whether the task is finished
        /// </summary>
        public bool IsFinished { get; protected set; } = false;


        /// <summary>
        /// Creates a new task
        /// </summary>
        public AgentBaseTask()
        {
            DependsOnTasks = new List<IAgentTask>();
        }

        /// <summary>
        /// Finishes the task successfully. Has no effect on an aborted task.
        /// </summary>
        public virtual void FinishTask()
        {
            if (State == TaskState.Aborted)
            {
                return;
            }
            StopAsSucceeded();
            IsFinished = true;
            DependsOnTasks.Clear();
            OnTaskFinished?.Invoke();
        }

        /// <summary>
        /// Finishes the task as failed. Has no effect on an aborted task.
        /// </summary>
        public virtual void FinishTaskAsFailed()
        {
            if (State == TaskState.Aborted)
            {
                return;
            }
            StopAsFailed();
            IsFinished = true;
            DependsOnTasks.Clear();
            OnTaskFinished?.Invoke();
        }

        /// <summary>
        /// Indicates that the task has to wait for at least one oter task to finish first
        /// Adds the tasks to the list of dependencies
        /// </summary>
        /// <param name="otherTasks">The other tasks which have to finish before this task can start</param>
        public void WaitFor(params AgentBaseTask[] otherTasks)
        {
            foreach (AgentBaseTask otherTask in otherTasks)
            {
                // detect immediate deadlocks
                // for more complex transitive deadlocks we should consider adding an analyzer in the future
                if (otherTask.DependsOnTasks.Contains(this))
                {
                    i5Debug.LogWarning($"Did not add task {otherTask} as dependency to {this}" +
                        $" because there is already an inverse dependency. Avoiding deadlock.", this);
                    continue;
                }
                // avoid duplicates
                if (!DependsOnTasks.Contains(otherTask))
                {
                    DependsOnTasks.Add(otherTask);
                }
            }
        }

        /// <summary>
        /// Invokes the <see cref="OnTaskAborted"/> event.
        /// </summary>
        protected void NotifyTaskAborted()
        {
            OnTaskAborted?.Invoke();
        }

        /// <summary>
        /// Aborts the task and sets its state to aborted
        /// </summary>
        public virtual void Abort()
        {
            if (State == TaskState.Running)
            {
                StopAsAborted();
                NotifyTaskAborted();
            }
            else if (State == TaskState.Waiting)
            {
                State = TaskState.Aborted;
                NotifyTaskAborted();
            }
        }

        /// <summary>
        /// Resets the task to be started again
        /// </summary>
        public override void Reset()
        {
            base.Reset();
            IsFinished = false;
        }
    }
}