import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { parseApiError } from '../../core/http/api-error';
import { ParsedApiError } from '../../core/models/bookinghub.models';
import { AuthService } from '../../core/services/auth.service';
import { ErrorBannerComponent } from '../../shared/components/error-banner.component';

interface DemoAccount {
  label: string;
  role: string;
  username: string;
  password: string;
}

@Component({
  selector: 'app-login-page',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, ErrorBannerComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login-page.html',
  styleUrl: './login-page.css',
})
export class LoginPage {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly submitting = signal(false);
  readonly error = signal<ParsedApiError | null>(null);
  readonly forbiddenReason = signal(
    this.route.snapshot.queryParamMap.get('reason') === 'forbidden',
  );
  readonly returnUrl = this.route.snapshot.queryParamMap.get('returnUrl') || '/admin';

  readonly demoAccounts: readonly DemoAccount[] = [
    { label: 'Platform Admin', role: 'platform-admin', username: 'platform-admin', password: 'Admin123!' },
    { label: 'Tenant Admin', role: 'tenant-admin', username: 'tenant-admin', password: 'Tenant123!' },
    { label: 'Travel Agent', role: 'agent', username: 'agent-user', password: 'Agent123!' },
    { label: 'Guest', role: 'guest', username: 'guest-user', password: 'Guest123!' },
  ];

  readonly form = this.fb.nonNullable.group({
    username: ['', [Validators.required]],
    password: ['', [Validators.required]],
  });

  readonly currentUser = this.auth.user;
  readonly isAuthenticated = this.auth.isAuthenticated;

  fillDemo(account: DemoAccount): void {
    this.form.patchValue({
      username: account.username,
      password: account.password,
    });
    this.error.set(null);
  }

  submit(): void {
    if (this.form.invalid || this.submitting()) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.error.set(null);
    this.forbiddenReason.set(false);

    const { username, password } = this.form.getRawValue();
    this.auth.login(username, password).subscribe({
      next: () => {
        this.submitting.set(false);
        const target =
          this.returnUrl === '/admin' && !this.auth.isPlatformAdmin() ? '/' : this.returnUrl;
        void this.router.navigateByUrl(target);
      },
      error: (err) => {
        this.submitting.set(false);
        this.error.set(parseApiError(err, 'Invalid username or password.'));
      },
    });
  }

  signOut(): void {
    this.auth.logout();
  }
}
