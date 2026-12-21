import { useState } from 'react';
import type { TaskItem, TaskStatus } from '../types';
import TaskForm from './TaskForm';

interface TaskCardProps {
  task: TaskItem;
  onUpdate: (id: number, input: Parameters<React.ComponentProps<typeof TaskForm>['onSubmit']>[0]) => Promise<void>;
  onDelete: (id: number) => Promise<void>;
  onStatusChange: (task: TaskItem, status: TaskStatus) => Promise<void>;
}

const NEXT_STATUS: Record<TaskStatus, TaskStatus | null> = {
  Todo: 'InProgress',
  InProgress: 'Done',
  Done: null,
};

function formatDate(value: string | null): string | null {
  if (!value) return null;
  return new Date(value).toLocaleDateString(undefined, {
    year: 'numeric',
    month: 'short',
    day: 'numeric',
  });
}

export default function TaskCard({ task, onUpdate, onDelete, onStatusChange }: TaskCardProps) {
  const [editing, setEditing] = useState(false);
  const [busy, setBusy] = useState(false);
  const due = formatDate(task.dueDate);
  const next = NEXT_STATUS[task.status];

  async function handleDelete() {
    if (!window.confirm(`Delete "${task.title}"?`)) return;
    setBusy(true);
    try {
      await onDelete(task.id);
    } finally {
      setBusy(false);
    }
  }

  async function handleAdvance() {
    if (!next) return;
    setBusy(true);
    try {
      await onStatusChange(task, next);
    } finally {
      setBusy(false);
    }
  }

  if (editing) {
    return (
      <article className="task-card editing">
        <TaskForm
          initial={{
            title: task.title,
            description: task.description,
            status: task.status,
            priority: task.priority,
            dueDate: task.dueDate,
          }}
          submitLabel="Save changes"
          onSubmit={async (input) => {
            await onUpdate(task.id, input);
            setEditing(false);
          }}
          onCancel={() => setEditing(false)}
        />
      </article>
    );
  }

  return (
    <article className={`task-card priority-${task.priority.toLowerCase()}`}>
      <header>
        <h3>{task.title}</h3>
        <span className={`badge badge-${task.priority.toLowerCase()}`}>{task.priority}</span>
      </header>

      {task.description && <p className="description">{task.description}</p>}
      {due && <p className="due">Due {due}</p>}

      <footer>
        {next && (
          <button type="button" onClick={handleAdvance} disabled={busy}>
            {next === 'Done' ? 'Mark done' : 'Start'}
          </button>
        )}
        <button type="button" onClick={() => setEditing(true)} disabled={busy}>
          Edit
        </button>
        <button type="button" className="danger" onClick={handleDelete} disabled={busy}>
          Delete
        </button>
      </footer>
    </article>
  );
}
