import { useCallback, useEffect, useState } from 'react';
import { ApiError, api } from '../api';
import type { TaskInput, TaskItem, TaskPriority, TaskStatus } from '../types';
import TaskCard from '../components/TaskCard';
import TaskForm from '../components/TaskForm';

interface TasksPageProps {
  email: string;
  onSignOut: () => void;
}

const COLUMNS: { status: TaskStatus; label: string }[] = [
  { status: 'Todo', label: 'To do' },
  { status: 'InProgress', label: 'In progress' },
  { status: 'Done', label: 'Done' },
];

const PRIORITIES: TaskPriority[] = ['Low', 'Medium', 'High'];

export default function TasksPage({ email, onSignOut }: TasksPageProps) {
  const [tasks, setTasks] = useState<TaskItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [statusFilter, setStatusFilter] = useState<TaskStatus | ''>('');
  const [priorityFilter, setPriorityFilter] = useState<TaskPriority | ''>('');

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const data = await api.listTasks(
        statusFilter || undefined,
        priorityFilter || undefined,
      );
      setTasks(data);
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) {
        onSignOut();
        return;
      }
      setError(err instanceof Error ? err.message : 'Could not load tasks.');
    } finally {
      setLoading(false);
    }
  }, [statusFilter, priorityFilter, onSignOut]);

  useEffect(() => {
    void load();
  }, [load]);

  async function handleCreate(input: TaskInput) {
    await api.createTask(input);
    await load();
  }

  async function handleUpdate(id: number, input: TaskInput) {
    await api.updateTask(id, input);
    await load();
  }

  async function handleDelete(id: number) {
    await api.deleteTask(id);
    await load();
  }

  async function handleStatusChange(task: TaskItem, status: TaskStatus) {
    await api.updateTask(task.id, {
      title: task.title,
      description: task.description,
      status,
      priority: task.priority,
      dueDate: task.dueDate,
    });
    await load();
  }

  return (
    <div className="tasks-page">
      <header className="app-header">
        <h1>TaskFlow</h1>
        <div className="header-actions">
          <span className="user-email">{email}</span>
          <button type="button" onClick={onSignOut}>
            Sign out
          </button>
        </div>
      </header>

      <section className="panel">
        <h2>New task</h2>
        <TaskForm submitLabel="Add task" onSubmit={handleCreate} />
      </section>

      <section className="panel filters">
        <label>
          Status
          <select
            value={statusFilter}
            onChange={(e) => setStatusFilter(e.target.value as TaskStatus | '')}
          >
            <option value="">All</option>
            {COLUMNS.map((c) => (
              <option key={c.status} value={c.status}>
                {c.label}
              </option>
            ))}
          </select>
        </label>

        <label>
          Priority
          <select
            value={priorityFilter}
            onChange={(e) => setPriorityFilter(e.target.value as TaskPriority | '')}
          >
            <option value="">All</option>
            {PRIORITIES.map((p) => (
              <option key={p} value={p}>
                {p}
              </option>
            ))}
          </select>
        </label>

        <span className="task-count">
          {tasks.length} task{tasks.length === 1 ? '' : 's'}
        </span>
      </section>

      {error && <p className="error panel">{error}</p>}
      {loading ? (
        <p className="panel muted">Loading tasks…</p>
      ) : (
        <div className="board">
          {COLUMNS.map((column) => {
            const columnTasks = tasks.filter((t) => t.status === column.status);
            return (
              <section key={column.status} className="column">
                <h2>
                  {column.label} <span className="count">{columnTasks.length}</span>
                </h2>
                {columnTasks.length === 0 ? (
                  <p className="muted empty">Nothing here.</p>
                ) : (
                  columnTasks.map((task) => (
                    <TaskCard
                      key={task.id}
                      task={task}
                      onUpdate={handleUpdate}
                      onDelete={handleDelete}
                      onStatusChange={handleStatusChange}
                    />
                  ))
                )}
              </section>
            );
          })}
        </div>
      )}
    </div>
  );
}
